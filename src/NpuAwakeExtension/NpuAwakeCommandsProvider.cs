using System.ComponentModel;
using System.Diagnostics;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using NpuTools.Awake.Commands;
using NpuTools.Awake.Pages;
using NpuTools.Awake.Services;

namespace NpuTools.Awake;

internal sealed partial class NpuAwakeCommandsProvider : CommandProvider
{
    private readonly AwakeService _awakeService;
    private readonly AwakeSettingsManager _settingsManager;
    private readonly ICommandItem[] _commands;
    private readonly ICommandItem[] _dockBands;

    public NpuAwakeCommandsProvider(AwakeService awakeService)
    {
        _awakeService = awakeService;
        _settingsManager = new AwakeSettingsManager(_awakeService);
        Id = "com.local.nputools.awake";
        DisplayName = "NPU Awake";
        Icon = AwakeVisuals.Power;
        Settings = _settingsManager.Settings;

        // Daemon is killed when the extension process is killed (e.g. on CmdPal reload).
        // Restart it if an active override is still persisted. Off the constructor
        // because it reads files and may spawn a process.
        _ = Task.Run(RestartDaemonIfOverrideActive);

        _commands =
        [
            new CommandItem(new ToggleAwakeCommand(_awakeService)) { Title = "Awake", Subtitle = "Toggle keep-awake using the default mode", Icon = AwakeVisuals.Power },
            new CommandItem(new AwakeForPage(_awakeService)) { Title = "Awake For…", Subtitle = "Type minutes, then press Enter", Icon = AwakeVisuals.Clock },
            new CommandItem(new AwakeUntilPage(_awakeService)) { Title = "Awake Until…", Subtitle = "Type a local time, then press Enter", Icon = AwakeVisuals.Calendar },
            new CommandItem(new LetSleepCommand(_awakeService)) { Title = "Let Sleep", Subtitle = "Cancel active manual keep-awake", Icon = AwakeVisuals.Moon },
            new CommandItem(new AwakeDashboardPage(_awakeService)) { Title = "Awake Dashboard", Subtitle = "Status, shortcuts, daemon controls", Icon = AwakeVisuals.List },
        ];

        _dockBands =
        [
            new CommandItem(new AwakeDockCommand(_awakeService)) { Title = "Awake", Subtitle = "Toggle the current keep-awake state", Icon = Icon },
        ];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override ICommandItem[]? GetDockBands() => _dockBands;

    private void RestartDaemonIfOverrideActive()
    {
        try
        {
            if (_awakeService.GetStatus().Override is not null)
            {
                _awakeService.EnsureDaemonRunning();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            Debug.WriteLine($"Awake daemon restart failed: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
