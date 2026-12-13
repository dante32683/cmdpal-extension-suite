// ------------------------------------------------------------
// 
// Copyright (c) Jiří Polášek. All rights reserved.
// 
// ------------------------------------------------------------

using System.ComponentModel;
using System.Runtime.CompilerServices;
using Windows.Media.Control;

namespace JPSoftworks.MediaControlsExtension.Services;

internal sealed partial class MediaService : INotifyPropertyChanged, IDisposable
{
    public event EventHandler? LoadingStatusChanged;
    public event EventHandler? Initialized;
    public event EventHandler? CurrentMediaPlaybackChanged;
    public event EventHandler? MediaSourcesChanged;
    public event EventHandler<MediaSource?>? CurrentMediaSourceChanged;

    private readonly ThrottledAction _currentMediaPlaybackChangedAction;
    private readonly ThrottledAction _currentMediaSourceChangedAction;
    private readonly ThrottledAction _mediaSourcesChangedAction;

    private readonly ThrottledAction _refreshAction;

    // Guards _sourcesByAppId and CurrentSource: session events and the throttled refresh
    // arrive on different threads.
    private readonly Lock _sourcesLock = new();
    private readonly Dictionary<string, MediaSource> _sourcesByAppId = new();
    private readonly List<MediaSource> _sourcesInOrder = [];
    private MediaSource[] _sources = [];

    private bool _disposed;
    private bool _hasPendingCurrentMediaPlaybackChanged;
    private bool _hasPendingCurrentMediaSourceChanged;
    private bool _hasPendingMediaSourcesChanged;

    private MediaSource? _pendingCurrentMediaSource;
    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;

    public MediaSource? CurrentSource
    {
        get;
        private set
        {
            // Compare instances, not app IDs: MediaSource.Equals matches by app ID, which once kept a
            // replaced source here while the dock band listened to it and showed a stale track.
            if (ReferenceEquals(field, value))
            {
                return;
            }

            if (field != null)
            {
                field.PlaybackInfoChanged -= this.OnCurrentMediaPlaybackInfoChanged;
                field.MediaPropertiesUpdated -= this.OnCurrentMediaPlaybackInfoChanged;
            }

            field = value;

            if (field != null)
            {
                field.PlaybackInfoChanged += this.OnCurrentMediaPlaybackInfoChanged;
                field.MediaPropertiesUpdated += this.OnCurrentMediaPlaybackInfoChanged;
            }

            this.PropertyChanged?.Invoke(this, new(nameof(this.CurrentSource)));

            this._pendingCurrentMediaSource = value;
            this._hasPendingCurrentMediaSourceChanged = true;
            this._currentMediaSourceChangedAction.Invoke();
        }
    }

    /// <summary>A snapshot of the tracked sources; safe to enumerate on any thread.</summary>
    public IReadOnlyList<MediaSource> Sources => Volatile.Read(ref this._sources);

    public bool IsLoading
    {
        get;
        private set
        {
            if (this.SetField(ref field, value))
            {
                this.LoadingStatusChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    internal GlobalSystemMediaTransportControlsSessionManager SessionManager => this._sessionManager ?? throw new InvalidOperationException("MediaService is not initialized. Call InitializeAsync first.");

    public MediaService()
    {
        this._refreshAction = new(100, this.RefreshCore);
        this._mediaSourcesChangedAction = new(100, this.FireMediaSourcesChanged);
        this._currentMediaSourceChangedAction = new(100, this.FireCurrentMediaSourceChanged);
        this._currentMediaPlaybackChangedAction = new(100, this.FireCurrentMediaPlaybackChanged);
    }

    public void Dispose()
    {
        if (this._disposed)
        {
            return;
        }

        if (this._sessionManager != null)
        {
            this._sessionManager!.SessionsChanged -= this.SessionManagerOnSessionsChanged;
            this._sessionManager!.CurrentSessionChanged -= this.SessionManagerOnCurrentSessionChanged;
        }

        lock (this._sourcesLock)
        {
            foreach (var source in this._sourcesByAppId.Values)
            {
                source.Dispose();
            }

            this.CurrentSource = null;
            this._sources = [];
            this._sourcesInOrder.Clear();
            this._sourcesByAppId.Clear();
        }

        this._refreshAction.Dispose();
        this._mediaSourcesChangedAction.Dispose();
        this._currentMediaSourceChangedAction.Dispose();
        this._currentMediaPlaybackChangedAction.Dispose();

        this._disposed = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnCurrentMediaPlaybackInfoChanged(object? sender, EventArgs e)
    {
        this._hasPendingCurrentMediaPlaybackChanged = true;
        this._currentMediaPlaybackChangedAction.Invoke();
    }

    public async Task InitializeAsync()
    {
        Logger.LogInformation("Media Service initialization started...");

        this._sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        this._sessionManager.SessionsChanged += this.SessionManagerOnSessionsChanged;
        this._sessionManager.CurrentSessionChanged += this.SessionManagerOnCurrentSessionChanged;

        this.Initialized?.Invoke(this, EventArgs.Empty);

        this.RefreshCore();
    }

    private void Refresh()
    {
        this._refreshAction.Invoke();
    }

    /// <summary>
    /// Reconciles the tracked sources with the manager's sessions and picks the current one.
    /// Every source, the current one included, lives in <see cref="_sourcesByAppId"/>, so each
    /// session has exactly one source listening to it.
    /// </summary>
    private void RefreshCore()
    {
        if (this._disposed || this._sessionManager is not { } manager)
        {
            return;
        }

        this.IsLoading = true;
        try
        {
            lock (this._sourcesLock)
            {
                var changed = this.ReconcileSources(manager.GetSessions() ?? []);

                var currentSession = manager.GetCurrentSession();
                MediaSource? current = null;
                if (currentSession != null && !this._sourcesByAppId.TryGetValue(currentSession.SourceAppUserModelId, out current))
                {
                    // The current session appeared after GetSessions() ran; track it like any other.
                    current = this.AddSource(currentSession);
                    changed = true;
                }

                if (changed)
                {
                    Volatile.Write(ref this._sources, [.. this._sourcesInOrder]);
                    this._hasPendingMediaSourcesChanged = true;
                    this._mediaSourcesChangedAction.Invoke();
                }

                this.CurrentSource = current;
            }
        }
        catch (Exception ex)
        {
            Logger.LogError("Failed to refresh media sessions", ex);
        }
        finally
        {
            this.IsLoading = false;
        }
    }

    /// <returns>True when a source was added or removed.</returns>
    private bool ReconcileSources(IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions)
    {
        var changed = false;
        var currentAppIds = sessions.Select(s => s.SourceAppUserModelId).ToHashSet();

        foreach (var appId in this._sourcesByAppId.Keys.Except(currentAppIds).ToList())
        {
            var source = this._sourcesByAppId[appId];
            this._sourcesByAppId.Remove(appId);
            this._sourcesInOrder.Remove(source);
            Logger.LogInformation($"Media session ended: {appId}");

            try
            {
                source.Dispose();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex);
            }

            changed = true;
        }

        foreach (var session in sessions)
        {
            if (this._sourcesByAppId.TryGetValue(session.SourceAppUserModelId, out var existingSource))
            {
                // Moves events to a replaced session object and re-reads it.
                existingSource.UpdateSession(session);
            }
            else
            {
                this.AddSource(session);
                changed = true;
            }
        }

        return changed;
    }

    private MediaSource AddSource(GlobalSystemMediaTransportControlsSession session)
    {
        var source = new MediaSource(session);
        this._sourcesByAppId[session.SourceAppUserModelId] = source;
        this._sourcesInOrder.Add(source);
        Logger.LogInformation($"Media session started: {session.SourceAppUserModelId}");
        return source;
    }

    private void SessionManagerOnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        this.Refresh();
    }

    private void SessionManagerOnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        this.Refresh();
    }

    private void FireMediaSourcesChanged()
    {
        if (this._hasPendingMediaSourcesChanged)
        {
            this._hasPendingMediaSourcesChanged = false;
            this.MediaSourcesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void FireCurrentMediaSourceChanged()
    {
        if (this._hasPendingMediaSourcesChanged)
        {
            this.FireMediaSourcesChanged();
        }

        if (this._hasPendingCurrentMediaSourceChanged)
        {
            this._hasPendingCurrentMediaSourceChanged = false;
            this._hasPendingCurrentMediaPlaybackChanged = false;
            var source = this._pendingCurrentMediaSource;
            this.CurrentMediaSourceChanged?.Invoke(this, source);
            this.CurrentMediaPlaybackChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void FireCurrentMediaPlaybackChanged()
    {
        if (this._hasPendingCurrentMediaPlaybackChanged && !this._hasPendingCurrentMediaSourceChanged)
        {
            this._hasPendingCurrentMediaPlaybackChanged = false;
            this.CurrentMediaPlaybackChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        this.PropertyChanged?.Invoke(this, new(propertyName));
        return true;
    }
}
