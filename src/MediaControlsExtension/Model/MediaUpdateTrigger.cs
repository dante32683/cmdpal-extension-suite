// ------------------------------------------------------------
//
// Copyright (c) Jiří Polášek. All rights reserved.
//
// ------------------------------------------------------------

namespace JPSoftworks.MediaControlsExtension.Model;

/// <summary>
/// Why a <see cref="MediaSource"/> re-reads its media session.
/// </summary>
[Flags]
internal enum MediaUpdateTrigger
{
    None = 0,

    /// <summary>The session raised PlaybackInfoChanged: always tell listeners, since controls may have changed.</summary>
    PlaybackInfoChanged = 1,

    /// <summary>The session raised MediaPropertiesChanged: always reload the thumbnail and tell listeners.</summary>
    MediaPropertiesChanged = 2,

    /// <summary>
    /// A timeline update, a session swap, or startup: compare a fresh read with what the source shows
    /// and report only what differs, so a missed MediaPropertiesChanged cannot leave a stale track.
    /// </summary>
    Reconcile = 4,

    All = PlaybackInfoChanged | MediaPropertiesChanged | Reconcile,
}

/// <summary>
/// Triggers waiting for a session read to apply them. A newer read cancels an older one before it
/// applies, so triggers accumulate here and the read that does apply takes all of them at once.
/// </summary>
internal sealed class PendingMediaUpdate
{
    private int _pending;

    public void Add(MediaUpdateTrigger trigger) => Interlocked.Or(ref this._pending, (int)trigger);

    public MediaUpdateTrigger Take() => (MediaUpdateTrigger)Interlocked.Exchange(ref this._pending, 0);
}

/// <summary>
/// What an applied session read should do, given its triggers and what changed.
/// </summary>
internal static class MediaUpdatePolicy
{
    public static bool ShouldReloadThumbnail(MediaUpdateTrigger trigger, bool trackChanged)
        => trackChanged || trigger.HasFlag(MediaUpdateTrigger.MediaPropertiesChanged);

    public static bool ShouldRaisePlaybackChanged(MediaUpdateTrigger trigger, bool playbackChanged)
        => playbackChanged || trigger.HasFlag(MediaUpdateTrigger.PlaybackInfoChanged);

    public static bool ShouldRaiseMediaChanged(MediaUpdateTrigger trigger, bool mediaChanged)
        => mediaChanged || trigger.HasFlag(MediaUpdateTrigger.MediaPropertiesChanged);
}
