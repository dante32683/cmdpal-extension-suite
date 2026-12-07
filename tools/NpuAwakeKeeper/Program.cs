using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace NpuAwakeKeeper;

internal static class Program
{
    private const uint ES_CONTINUOUS = 0x80000000;
    private const uint ES_SYSTEM_REQUIRED = 0x00000001;
    private const uint ES_DISPLAY_REQUIRED = 0x00000002;

    private const string SingleInstanceMutexName = @"Local\NpuAwakeKeeper.SingleInstance";
    private const string StateFileName = "state.json";
    private const string StopFileName = "stop.flag";

    // A writer may still hold state.json when the watcher fires; re-read a few times.
    private const int ReadAttempts = 5;
    private const int ReadRetryDelayMs = 30;

    // WaitOne takes an int millisecond timeout (-1 means infinite), so cap a far-off expiry;
    // the loop re-evaluates after the wait.
    private const long MaxWaitMs = int.MaxValue - 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern uint SetThreadExecutionState(uint esFlags);

    private static int Main(string[] args)
    {
        if (args.Length < 2 || args[0] != "daemon")
        {
            Console.Error.WriteLine("Usage: NpuAwakeKeeper.exe daemon <supportDir>");
            return 1;
        }

        // One keeper per user session: a second copy (a race between two extension starts)
        // would only duplicate the same request, so it exits.
        using var instance = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            Console.Error.WriteLine("Another NpuAwakeKeeper is already running.");
            return 0;
        }

        try
        {
            RunDaemon(args[1]);
            return 0;
        }
        finally
        {
            // Clear execution state when the daemon exits for any reason.
            if (SetThreadExecutionState(ES_CONTINUOUS) == 0)
                Console.Error.WriteLine("Warning: failed to clear thread execution state on exit.");
        }
    }

    // State only changes when state.json is rewritten, stop.flag appears, or the current
    // override expires, so the loop sleeps on a watcher signal with the expiry as its timeout.
    private static void RunDaemon(string supportDir)
    {
        Directory.CreateDirectory(supportDir);

        string statePath = Path.Combine(supportDir, StateFileName);
        string stopPath = Path.Combine(supportDir, StopFileName);

        if (File.Exists(stopPath))
        {
            File.Delete(stopPath);
        }

        using var changed = new AutoResetEvent(false);
        using var watcher = new FileSystemWatcher(supportDir)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
        };
        void Signal(object? sender, FileSystemEventArgs e)
        {
            if (IsWatched(e.Name))
                changed.Set();
        }
        watcher.Changed += Signal;
        watcher.Created += Signal;
        watcher.Renamed += (s, e) => Signal(s, e);
        watcher.EnableRaisingEvents = true;

        Console.WriteLine("MODE: daemon");
        Console.WriteLine($"SUPPORT_DIR: {supportDir}");

        var state = new AwakeStateFile();
        while (!File.Exists(stopPath))
        {
            state = LoadState(statePath) ?? state;
            var decision = Decide(state, DateTimeOffset.UtcNow.ToUnixTimeSeconds());

            if (SetThreadExecutionState(decision.Flags) == 0 && decision.IsActive)
                Console.Error.WriteLine($"SetThreadExecutionState failed (flags=0x{decision.Flags:X8}); sleep prevention may not be active.");

            changed.WaitOne(WaitTimeoutMs(decision.ExpiryEpochSeconds));
        }
    }

    private static bool IsWatched(string? name) =>
        string.Equals(name, StateFileName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, StopFileName, StringComparison.OrdinalIgnoreCase);

    private static int WaitTimeoutMs(long? expiryEpochSeconds)
    {
        if (expiryEpochSeconds is not long expiry)
            return Timeout.Infinite;

        long remainingMs = expiry * 1000 - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return (int)Math.Clamp(remainingMs, 0, MaxWaitMs);
    }

    private static AwakeDecision Decide(AwakeStateFile state, long nowEpochSeconds)
    {
        var ov = state.Override;
        if (ov is not null && (ov.ExpiryEpochSeconds is not long exp || nowEpochSeconds < exp))
        {
            return new AwakeDecision(true, GetFlags(ov.Mode), ov.ExpiryEpochSeconds);
        }

        // Cleared or expired: drop the request and keep waiting; the extension stops the
        // process with stop.flag when nothing is active.
        return new AwakeDecision(false, ES_CONTINUOUS, null);
    }

    private static uint GetFlags(string? mode)
    {
        return string.Equals(mode, "screen-off", StringComparison.OrdinalIgnoreCase)
            ? ES_CONTINUOUS | ES_SYSTEM_REQUIRED
            : ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED;
    }

    /// <summary>
    /// Reads state.json. A missing or empty file means no override. Returns null when the
    /// file stays unreadable, so the caller keeps its last known state instead of dropping
    /// sleep prevention on a half-written file.
    /// </summary>
    private static AwakeStateFile? LoadState(string path)
    {
        for (int attempt = 0; attempt < ReadAttempts; attempt++)
        {
            try
            {
                if (!File.Exists(path))
                    return new AwakeStateFile();

                string raw = File.ReadAllText(path);
                return string.IsNullOrWhiteSpace(raw)
                    ? new AwakeStateFile()
                    : JsonSerializer.Deserialize<AwakeStateFile>(raw, JsonOptions) ?? new AwakeStateFile();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Thread.Sleep(ReadRetryDelayMs);
            }
        }

        Console.Error.WriteLine("Warning: state.json unreadable; keeping previous state.");
        return null;
    }

    private readonly record struct AwakeDecision(bool IsActive, uint Flags, long? ExpiryEpochSeconds);

    private sealed class AwakeStateFile
    {
        [JsonPropertyName("override")]
        public AwakeOverride? Override { get; set; }
    }

    private sealed class AwakeOverride
    {
        [JsonPropertyName("mode")]
        public string Mode { get; set; } = "indefinite";

        [JsonPropertyName("expiryEpochSeconds")]
        public long? ExpiryEpochSeconds { get; set; }
    }
}
