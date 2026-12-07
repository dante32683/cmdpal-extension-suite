using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace SimpleAnalyticsExtension;

public sealed partial class SimpleAnalyticsExtensionCommandsProvider : CommandProvider
{
    private static readonly IconInfo ProviderIcon = new("\uE701");
    private readonly BatteryService _battery = new();
    private readonly NetworkService _network = new();
    private readonly CpuService _cpu = new();
    private readonly BatteryDockPage _batteryBand;
    private readonly WifiDockPage _wifiBand;
    private readonly CpuDockPage _cpuBand;
    private readonly ICommandItem[] _commands;
    private readonly ICommandItem[] _bands;

    public SimpleAnalyticsExtensionCommandsProvider()
    {
        Id = "com.dziad.simpleanalyticsextension";
        DisplayName = "Simple Analytics";
        Icon = ProviderIcon;

        _batteryBand = new BatteryDockPage(_battery);
        _wifiBand = new WifiDockPage(_network);
        _cpuBand = new CpuDockPage(_cpu);

        _commands = [
            new CommandItem(new SimpleAnalyticsExtensionPage(_battery, _network, _cpu)) { Title = DisplayName, Subtitle = "Battery, Wi-Fi, and CPU dock analytics", Icon = Icon },
        ];

        _bands = [
            new CommandItem(_batteryBand) { Title = "Battery", Subtitle = "Charge level and power status", Icon = BatteryDockPage.AddBandIcon },
            new CommandItem(_wifiBand) { Title = "Wi-Fi", Subtitle = "Connection and network throughput", Icon = WifiDockPage.AddBandIcon },
            new CommandItem(_cpuBand) { Title = "CPU", Subtitle = "Processor usage and load", Icon = CpuDockPage.AddBandIcon },
        ];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override ICommandItem[]? GetDockBands() => _bands;

    public override void Dispose()
    {
        base.Dispose();
        _batteryBand.Dispose();
        _wifiBand.Dispose();
        _cpuBand.Dispose();
        _battery.Dispose();
        _cpu.Dispose();
    }
}
