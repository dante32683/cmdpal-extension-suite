using System;
using System.Diagnostics;
using System.Threading;

namespace SimpleAnalyticsExtension;

internal sealed partial class CpuService : IDisposable
{
    private const int SampleCount = 3;
    private readonly double[] _cpuBuffer = new double[SampleCount];
    private int _cpuIdx;
    private int _cpuFilled;
    private bool _cpuAvailable;
    private readonly object _lock = new();
    private Timer? _sampleTimer;

    private long _prevIdle;
    private long _prevTotal;

    // Sampling starts on first use, so an unpinned CPU band costs nothing.
    private void EnsureSampling()
    {
        if (Volatile.Read(ref _sampleTimer) is not null)
            return;

        lock (_lock)
        {
            if (_sampleTimer is not null)
                return;

            // Prime the baseline, then sample every 5 s.
            _cpuAvailable = NativeMethods.GetSystemTimes(out _prevIdle, out var kernel, out var user);
            _prevTotal = _cpuAvailable ? kernel + user : 0;
            _sampleTimer = new Timer(SampleCpu, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _sampleTimer?.Dispose();
        }
    }

    private void SampleCpu(object? _)
    {
        try
        {
            if (!NativeMethods.GetSystemTimes(out long idle, out long kernel, out long user))
                return;
            long total = kernel + user;

            long deltaIdle = idle - _prevIdle;
            long deltaTotal = total - _prevTotal;

            _prevIdle = idle;
            _prevTotal = total;

            double usage = 0;
            if (deltaTotal > 0)
            {
                usage = Math.Clamp((1.0 - (double)deltaIdle / deltaTotal) * 100.0, 0, 100);
            }

            lock (_lock)
            {
                _cpuBuffer[_cpuIdx] = usage;
                _cpuIdx = (_cpuIdx + 1) % SampleCount;
                if (_cpuFilled < SampleCount) _cpuFilled++;
                _cpuAvailable = true;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"CPU sample failed: {ex}");
        }
    }

    public double GetCpuPercent()
    {
        EnsureSampling();
        lock (_lock)
        {
            if (!_cpuAvailable || _cpuFilled == 0) return 0;
            double sum = 0;
            for (int i = 0; i < _cpuFilled; i++)
                sum += _cpuBuffer[i];
            return sum / _cpuFilled;
        }
    }

    public bool IsAvailable
    {
        get
        {
            EnsureSampling();
            lock (_lock) return _cpuAvailable;
        }
    }
}
