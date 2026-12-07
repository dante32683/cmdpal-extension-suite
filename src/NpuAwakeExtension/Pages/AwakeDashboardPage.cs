using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using NpuTools.Awake.Commands;
using NpuTools.Awake.Services;

namespace NpuTools.Awake.Pages;

internal sealed partial class AwakeDashboardPage : ListPage
{
    private readonly AwakeService _awakeService;

    public AwakeDashboardPage(AwakeService awakeService)
    {
        _awakeService = awakeService;
        Id = "com.local.nputools.awake.dashboard";
        Title = "Awake Dashboard";
        Name = "Open";
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
    }

    public override IListItem[] GetItems()
    {
        var status = _awakeService.GetStatus();
        var settings = _awakeService.GetSettings();
        var items = new List<IListItem>
        {
            new ListItem(new ToggleAwakeCommand(_awakeService))
            {
                Title = AwakeTime.FormatOverride(status.Override),
                Subtitle = "Manual/session state",
                Icon = status.Override is null ? AwakeVisuals.Moon : AwakeVisuals.Power,
                Tags = [status.Override is null ? AwakeVisuals.MutedTag("sleep allowed") : AwakeVisuals.StatusTag("active")],
            },
            new ListItem(new AwakeForPage(_awakeService))
            {
                Title = "Awake For...",
                Subtitle = $"Default: {settings.DefaultDurationMinutes} minutes",
                Icon = AwakeVisuals.Clock,
                Tags = [AwakeVisuals.MutedTag("type minutes")],
            },
            new ListItem(new AwakeUntilPage(_awakeService))
            {
                Title = "Awake Until",
                Subtitle = $"Default: {settings.DefaultUntilTime}",
                Icon = AwakeVisuals.Calendar,
                Tags = [AwakeVisuals.MutedTag("type time")],
            },
            new ListItem(new LetSleepCommand(_awakeService))
            {
                Title = "Let Sleep",
                Subtitle = "Cancel the active manual keep-awake session",
                Icon = AwakeVisuals.Moon,
            },
            new ListItem(new NoOpCommand())
            {
                Title = status.DaemonPid is int pid ? $"Daemon running: PID {pid}" : "Daemon stopped",
                Subtitle = "Holds the sleep-prevention request while an override is active",
                Icon = status.DaemonPid is null ? AwakeVisuals.Stop : AwakeVisuals.Check,
                Tags = [status.DaemonPid is null ? AwakeVisuals.MutedTag("stopped") : AwakeVisuals.StatusTag("running")],
            },
            new ListItem(new StopDaemonCommand(_awakeService))
            {
                Title = "Stop Awake Daemon",
                Subtitle = "Advanced: keep-awake stops applying until the daemon restarts",
                Icon = AwakeVisuals.Stop,
                Tags = [AwakeVisuals.WarningTag("advanced")],
            },
        };

        return items.ToArray();
    }
}
