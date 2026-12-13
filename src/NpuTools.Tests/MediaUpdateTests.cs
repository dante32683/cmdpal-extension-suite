using JPSoftworks.MediaControlsExtension.Helpers;
using JPSoftworks.MediaControlsExtension.Model;
using Xunit;

namespace NpuTools.Tests;

public sealed class MediaUpdateTests
{
    [Fact]
    public void TriggersFromSupersededReadsReachTheReadThatApplies()
    {
        var pending = new PendingMediaUpdate();

        // Two events arrive; the first read is cancelled before it applies and takes nothing.
        pending.Add(MediaUpdateTrigger.MediaPropertiesChanged);
        pending.Add(MediaUpdateTrigger.Reconcile);

        Assert.Equal(MediaUpdateTrigger.MediaPropertiesChanged | MediaUpdateTrigger.Reconcile, pending.Take());
        Assert.Equal(MediaUpdateTrigger.None, pending.Take());
    }

    [Fact]
    public void ReconcileThatFindsNothingNewStaysQuiet()
    {
        var trigger = MediaUpdateTrigger.Reconcile;

        Assert.False(MediaUpdatePolicy.ShouldReloadThumbnail(trigger, trackChanged: false));
        Assert.False(MediaUpdatePolicy.ShouldRaiseMediaChanged(trigger, mediaChanged: false));
        Assert.False(MediaUpdatePolicy.ShouldRaisePlaybackChanged(trigger, playbackChanged: false));
    }

    [Fact]
    public void ReconcileThatFindsANewTrackUpdatesEverything()
    {
        // The missed-event case: no MediaPropertiesChanged arrived, but the session shows a new track.
        var trigger = MediaUpdateTrigger.Reconcile;

        Assert.True(MediaUpdatePolicy.ShouldReloadThumbnail(trigger, trackChanged: true));
        Assert.True(MediaUpdatePolicy.ShouldRaiseMediaChanged(trigger, mediaChanged: true));
    }

    [Fact]
    public void ExplicitEventsAlwaysNotify()
    {
        Assert.True(MediaUpdatePolicy.ShouldReloadThumbnail(MediaUpdateTrigger.MediaPropertiesChanged, trackChanged: false));
        Assert.True(MediaUpdatePolicy.ShouldRaiseMediaChanged(MediaUpdateTrigger.MediaPropertiesChanged, mediaChanged: false));
        Assert.True(MediaUpdatePolicy.ShouldRaisePlaybackChanged(MediaUpdateTrigger.PlaybackInfoChanged, playbackChanged: false));
    }

    [Fact]
    public async Task OnlyTheNewestLoadPublishesEvenWhenAnOlderOneFinishesLast()
    {
        var slow = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fast = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokens = new List<CancellationToken>();
        var published = new List<string?>();
        var publishedNewest = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var loader = new CoalescingAsyncLoader<TaskCompletionSource<string?>, string>(
            (source, token) =>
            {
                tokens.Add(token);
                return source.Task;
            },
            result =>
            {
                published.Add(result);
                publishedNewest.TrySetResult();
            });

        loader.Schedule(slow);
        loader.Schedule(fast);

        Assert.True(tokens[0].IsCancellationRequested, "a newer load cancels the older one's token");
        Assert.False(tokens[1].IsCancellationRequested);

        fast.SetResult("Die For You");
        await publishedNewest.Task.WaitAsync(TimeSpan.FromSeconds(5));
        slow.SetResult("Sex, Drugs, Etc.");
        await Task.Delay(50);

        Assert.Equal(["Die For You"], published);
        Assert.Equal("Die For You", loader.CurrentResult);
    }
}
