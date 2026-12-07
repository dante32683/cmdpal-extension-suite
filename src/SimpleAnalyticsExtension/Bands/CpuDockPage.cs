using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace SimpleAnalyticsExtension;

internal sealed partial class CpuDockPage : ListPage, IDisposable
{
    private readonly CpuService _cpu;
    private readonly ListItem _cpuItem;
    private readonly Timer _timer;
    private int _started;

    internal static readonly IconInfo AddBandIcon = new("\uEEA1");

    public CpuDockPage(CpuService cpu)
    {
        _cpu = cpu;

        Id = "com.dziad.simpleanalyticsextension.cpu";
        Name = "CPU";
        Icon = AddBandIcon;

        _cpuItem = new ListItem(new NoOpCommand())
        {
            Title = "CPU",
            Icon = AddBandIcon,
        };

        // Started by the first GetItems, so the timer runs only while the band is on the Dock.
        _timer = new Timer(Refresh, null, Timeout.Infinite, Timeout.Infinite);
    }

    public override IListItem[] GetItems()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _timer.Change(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5));
        }

        return [_cpuItem];
    }

    public void Dispose() => _timer.Dispose();

    private void Refresh(object? _)
    {
        try
        {
            _cpuItem.Title = _cpu.IsAvailable ? $"{_cpu.GetCpuPercent():F0}%" : "CPU unavailable";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Simple Analytics CPU refresh failed: {ex}");
            _cpuItem.Title = "CPU";
        }
    }
}
