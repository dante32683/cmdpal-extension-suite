// ------------------------------------------------------------
// 
// Copyright (c) Jiří Polášek. All rights reserved.
// 
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace JPSoftworks.MediaControlsExtension.Model;

internal sealed partial class MediaSource : BaseObservable, IDisposable
{
    private readonly CoalescingAsyncLoader<GlobalSystemMediaTransportControlsSession, object> _mediaUpdateLoader;
    private readonly CoalescingAsyncLoader<IRandomAccessStreamReference?, ThumbnailInfo> _thumbnailLoader;
    private readonly PendingMediaUpdate _pendingUpdate = new();
    private readonly Lock _applyLock = new();
    private string? _trackKey;
    private bool _disposed;

    public event EventHandler? MediaPropertiesUpdated;
    public event EventHandler? PlaybackInfoChanged;
    public event EventHandler? ThumbnailChanged;

    public bool HasProperties
    {
        get;
        private set => this.SetField(ref field, value);
    }

    public string Name
    {
        get;
        set => this.SetField(ref field, value);
    } = "";

    public string Artist
    {
        get;
        set => this.SetField(ref field, value);
    } = "";

    public bool IsPlaying
    {
        get;
        set => this.SetField(ref field, value);
    }

    public string? ApplicationIconPath
    {
        get;
        private set => this.SetField(ref field, value);
    }

    public string? ApplicationName
    {
        get;
        private set => this.SetField(ref field, value);
    }

    public ThumbnailInfo? ThumbnailInfo
    {
        get;
        private set => this.SetField(ref field, value);
    }

    public IAppInfo? AppInfo
    {
        get;
        private set => this.SetField(ref field, value);
    }

    public MediaPlaybackType PlaybackType
    {
        get;
        private set => this.SetField(ref field, value);
    }

    public string SessionId { get; }

    public GlobalSystemMediaTransportControlsSession Session { get; private set; }

    /// <summary>
    /// Points this source at the session object the manager reports now. Windows can replace an app's
    /// session object while its app ID stays the same, so events move to the new object, and the
    /// source re-reads it in case a change happened while it listened to the old one.
    /// </summary>
    public void UpdateSession(GlobalSystemMediaTransportControlsSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!ReferenceEquals(session, this.Session))
        {
            this.UnhookSession();
            this.Session = session;
            this.HookSession();
        }

        this.TriggerUpdate(MediaUpdateTrigger.Reconcile);
    }

    private bool _eventsSubscribed;

    private void HookSession()
    {
        try
        {
            this.Session.MediaPropertiesChanged += this.SessionOnMediaPropertiesChanged;
            this.Session.PlaybackInfoChanged += this.SessionOnPlaybackInfoChanged;
            this.Session.TimelinePropertiesChanged += this.SessionOnTimelinePropertiesChanged;
            this._eventsSubscribed = true;
        }
        catch (Exception ex)
        {
            this._eventsSubscribed = false;
            Logger.LogWarning($"Could not subscribe to events for {this.SessionId}: {ex.Message}");
        }
    }

    private void UnhookSession()
    {
        if (this._eventsSubscribed)
        {
            try
            {
                this.Session.MediaPropertiesChanged -= this.SessionOnMediaPropertiesChanged;
                this.Session.PlaybackInfoChanged -= this.SessionOnPlaybackInfoChanged;
                this.Session.TimelinePropertiesChanged -= this.SessionOnTimelinePropertiesChanged;
            }
            catch
            {
                // Ignore errors during unsubscription
            }
        }

        this._eventsSubscribed = false;
    }

    public MediaSource(GlobalSystemMediaTransportControlsSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        this.Session = session;
        this.SessionId = session.SourceAppUserModelId;

        this._thumbnailLoader = new(
            static (reference, token) => ThumbnailLoader.LoadAsync(reference, 20, 20, token),
            info =>
            {
                if (info != this.ThumbnailInfo)
                {
                    this.ThumbnailInfo = info;
                    this.ThumbnailChanged?.Invoke(this, EventArgs.Empty);
                }
            },
            _ => { }
        );

        this._mediaUpdateLoader = new(
            async (sessionToRead, token) =>
            {
                await this.UpdatePropertiesFromSession(sessionToRead, token);
                return null;
            },
            _ => { },
            _ => { }
        );

        this.HookSession();
        this.TriggerUpdate(MediaUpdateTrigger.All);
    }

    public void Dispose()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;

        this.UnhookSession();

        this._thumbnailLoader.Dispose();
        this._mediaUpdateLoader.Dispose();

        this.ThumbnailInfo?.Stream?.Dispose();
        this.ThumbnailInfo = null;
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        this.OnPropertyChanged(propertyName!);
    }

    private void SessionOnPlaybackInfoChanged(
        GlobalSystemMediaTransportControlsSession sender,
        PlaybackInfoChangedEventArgs args)
    {
        this.TriggerUpdate(MediaUpdateTrigger.PlaybackInfoChanged);
    }

    private void SessionOnMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        MediaPropertiesChangedEventArgs args)
    {
        this.TriggerUpdate(MediaUpdateTrigger.MediaPropertiesChanged);
    }

    // Players raise TimelinePropertiesChanged every few seconds while playing and when a track
    // starts. MediaPropertiesChanged alone is not enough: on 2026-12-12 the Spotify dock band kept
    // an old title for minutes while a freshly started subscriber saw every change. Reconciling on
    // the timeline signal re-syncs the source within one tick; a read that changes nothing raises nothing.
    private void SessionOnTimelinePropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        TimelinePropertiesChangedEventArgs args)
    {
        this.TriggerUpdate(MediaUpdateTrigger.Reconcile);
    }

    private void TriggerUpdate(MediaUpdateTrigger trigger)
    {
        if (this._disposed)
        {
            return;
        }

        this._pendingUpdate.Add(trigger);
        this._mediaUpdateLoader.Schedule(this.Session);
    }

    private void ScheduleThumbnailUpdate(IRandomAccessStreamReference? thumbnailRef)
    {
        this._thumbnailLoader.Schedule(thumbnailRef);
    }

    private async Task UpdatePropertiesFromSession(
        GlobalSystemMediaTransportControlsSession session,
        CancellationToken cancellationToken)
    {
        if (this.AppInfo == null)
        {
            try
            {
                this.AppInfo = UpdateAppDisplayInfo(session);
                this.ApplicationName = this.AppInfo.DisplayName ?? "";
                this.ApplicationIconPath = this.AppInfo.IconPath;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex);
            }
        }

        GlobalSystemMediaTransportControlsSessionMediaProperties? mediaProperties;
        bool isPlaying;
        try
        {
            mediaProperties = await session.TryGetMediaPropertiesAsync()!;
            isPlaying = session.GetPlaybackInfo()?.PlaybackStatus ==
                        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch (Exception ex)
        {
            // The triggers stay pending, so the next session event retries them.
            Logger.LogError("Failed to read the media session of " + session.SourceAppUserModelId, ex);
            return;
        }

        // A newer read was scheduled while this one waited; it applies the pending triggers instead,
        // so an older, slower read can never overwrite newer track details.
        if (cancellationToken.IsCancellationRequested || this._disposed)
        {
            return;
        }

        MediaUpdateTrigger trigger;
        bool playbackChanged;
        bool mediaChanged;
        lock (this._applyLock)
        {
            trigger = this._pendingUpdate.Take();

            playbackChanged = this.IsPlaying != isPlaying;
            this.IsPlaying = isPlaying;

            var oldMedia = (this.HasProperties, this.Name, this.Artist, this.PlaybackType);
            var oldTrackKey = this._trackKey;
            if (mediaProperties != null)
            {
                this.HasProperties = true;
                this.Name = mediaProperties.Title ?? string.Empty;
                this.Artist = mediaProperties.Artist ?? string.Empty;
                this.PlaybackType = mediaProperties.PlaybackType ?? MediaPlaybackType.Unknown;
                this._trackKey = string.Join('\u001f', this.Name, this.Artist, mediaProperties.AlbumTitle ?? string.Empty);

                if (mediaProperties.Thumbnail != null &&
                    MediaUpdatePolicy.ShouldReloadThumbnail(trigger, oldTrackKey != this._trackKey))
                {
                    this.ScheduleThumbnailUpdate(mediaProperties.Thumbnail);
                }
            }
            else
            {
                this.HasProperties = false;
                this.Name = string.Empty;
                this.Artist = string.Empty;
                this.PlaybackType = MediaPlaybackType.Unknown;
                this.ThumbnailInfo = null;
                this._trackKey = null;
            }

            mediaChanged = oldMedia != (this.HasProperties, this.Name, this.Artist, this.PlaybackType);
        }

        if (MediaUpdatePolicy.ShouldRaisePlaybackChanged(trigger, playbackChanged))
        {
            this.PlaybackInfoChanged?.Invoke(this, EventArgs.Empty);
        }

        if (MediaUpdatePolicy.ShouldRaiseMediaChanged(trigger, mediaChanged))
        {
            this.MediaPropertiesUpdated?.Invoke(this, EventArgs.Empty);
        }
    }

    private static IAppInfo UpdateAppDisplayInfo(GlobalSystemMediaTransportControlsSession session)
    {
        if (string.IsNullOrWhiteSpace(session.SourceAppUserModelId))
        {
            return EmptyAppInfo.Instance;
        }

        var appInfo = ModernAppHelper.Get(session.SourceAppUserModelId);
        if (appInfo != null)
        {
            var appDisplayInfo = appInfo.DisplayInfo;
            if (appDisplayInfo != null)
            {
                return new ModernAppInfo(appInfo, PackageIconHelper.GetBestIconPath(session.SourceAppUserModelId));
            }
        }

        var desktopApp = DesktopAppHelper.GetExecutable(session.SourceAppUserModelId);
        if (desktopApp is not null)
        {
            return desktopApp;
        }

        return EmptyAppInfo.Instance;
    }

    private bool Equals(MediaSource other)
    {
        return this.SessionId == other.SessionId;
    }

    public override bool Equals(object? obj)
    {
        return ReferenceEquals(this, obj) || (obj is MediaSource other && this.Equals(other));
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(this.SessionId);
    }

    public override string ToString()
    {
        return $"MediaSource: AppId: {this.SessionId}, {nameof(this.Name)}: {this.Name}, {nameof(this.Artist)}: {this.Artist}, {nameof(this.IsPlaying)}: {this.IsPlaying}, {nameof(this.ApplicationIconPath)}: {this.ApplicationIconPath}, {nameof(this.ApplicationName)}: {this.ApplicationName}, {nameof(this.AppInfo)}: {this.AppInfo}, {nameof(this.PlaybackType)}: {this.PlaybackType}, {nameof(this.Session)}: {this.Session}";
    }

    public void Update()
    {
        this.TriggerUpdate(MediaUpdateTrigger.All);
    }
}
