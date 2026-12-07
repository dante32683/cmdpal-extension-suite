using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using NpuTools.Awake.Models;
using NpuTools.Awake.Services;

namespace NpuTools.Awake.Commands;

internal sealed partial class AwakeForMinutesCommand : InvokableCommand
{
    private readonly AwakeService _awakeService;
    private readonly int _minutes;

    public AwakeForMinutesCommand(AwakeService awakeService, int minutes)
    {
        _awakeService = awakeService;
        _minutes = minutes;
        Id = $"com.local.nputools.awake.for.{minutes}";
        Name = $"Start for {minutes} minutes";
        Icon = AwakeVisuals.Clock;
    }

    public override CommandResult Invoke()
    {
        bool ok = _awakeService.SetOverride(new AwakeOverride { Mode = "timed", ExpiryEpochSeconds = AwakeTime.FromMinutes(_minutes) });
        return CommandResult.ShowToast(ok ? $"PC will stay awake for {_minutes} minute(s)." : "Awake keeper could not be started.");
    }
}

internal sealed partial class AwakeUntilTimeCommand : InvokableCommand
{
    private readonly AwakeService _awakeService;
    private readonly string _time;

    public AwakeUntilTimeCommand(AwakeService awakeService, string time)
    {
        _awakeService = awakeService;
        _time = time;
        Id = $"com.local.nputools.awake.until.{time.Replace(':', '-')}";
        Name = $"Start until {time}";
        Icon = AwakeVisuals.Calendar;
    }

    public override CommandResult Invoke()
    {
        long? epoch = AwakeTime.ParseUntilToEpoch(_time);
        if (epoch is null)
        {
            return CommandResult.ShowToast("Use HH:mm, like 17:30.");
        }

        bool ok = _awakeService.SetOverride(new AwakeOverride { Mode = "until", ExpiryEpochSeconds = epoch });
        return CommandResult.ShowToast(ok ? $"PC will stay awake until {_time}." : "Awake keeper could not be started.");
    }
}
