using System;
using System.IO;
using NpuTools.Awake.Models;
using NpuTools.Awake.Services;
using Xunit;

namespace NpuTools.Tests;

public sealed class AwakeJsonTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"AwakeJsonTests_{Guid.NewGuid():N}");

    public AwakeJsonTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string TempFile(string name) => Path.Combine(_dir, name);

    // ── AwakeSettings ──────────────────────────────────────────────────────────

    [Fact]
    public void AwakeSettings_RoundTrips_DefaultValues()
    {
        string path = TempFile("settings.json");
        var original = new AwakeSettings();
        AwakeJson.AtomicWrite(path, original, AwakeJsonContext.Default.AwakeSettings);

        var loaded = AwakeJson.Read(path, new AwakeSettings(), AwakeJsonContext.Default.AwakeSettings);

        Assert.Equal("indefinite", loaded.DefaultAwakeMode);
        Assert.True(loaded.ShowSuccessToasts);
        Assert.Equal(60, loaded.DefaultDurationMinutes);
        Assert.Equal("17:00", loaded.DefaultUntilTime);
    }

    [Fact]
    public void AwakeSettings_RoundTrips_CustomValues()
    {
        string path = TempFile("settings2.json");
        var original = new AwakeSettings
        {
            DefaultAwakeMode = "screen-off",
            ShowSuccessToasts = false,
            DefaultDurationMinutes = 120,
            DefaultUntilTime = "18:30",
        };

        AwakeJson.AtomicWrite(path, original, AwakeJsonContext.Default.AwakeSettings);
        var loaded = AwakeJson.Read(path, new AwakeSettings(), AwakeJsonContext.Default.AwakeSettings);

        Assert.Equal("screen-off", loaded.DefaultAwakeMode);
        Assert.False(loaded.ShowSuccessToasts);
        Assert.Equal(120, loaded.DefaultDurationMinutes);
        Assert.Equal("18:30", loaded.DefaultUntilTime);
    }

    [Fact]
    public void AwakeSettings_UsesJsonPropertyNames()
    {
        string path = TempFile("settings3.json");
        AwakeJson.AtomicWrite(path, new AwakeSettings { DefaultAwakeMode = "timed" }, AwakeJsonContext.Default.AwakeSettings);

        string json = File.ReadAllText(path);
        Assert.Contains("\"defaultAwakeMode\"", json);
        Assert.Contains("\"showSuccessToasts\"", json);
        Assert.DoesNotContain("\"DefaultAwakeMode\"", json);
    }

    [Fact]
    public void AwakeSettings_MissingFile_ReturnsFallback()
    {
        var fallback = new AwakeSettings { DefaultDurationMinutes = 999 };
        var result = AwakeJson.Read(TempFile("nonexistent.json"), fallback, AwakeJsonContext.Default.AwakeSettings);
        Assert.Equal(999, result.DefaultDurationMinutes);
    }

    // ── AwakeStateFile ─────────────────────────────────────────────────────────

    [Fact]
    public void AwakeStateFile_RoundTrips_WithOverride()
    {
        string path = TempFile("state.json");
        var original = new AwakeStateFile
        {
            Override = new AwakeOverride { Mode = "timed", ExpiryEpochSeconds = 9999999L },
        };

        AwakeJson.AtomicWrite(path, original, AwakeJsonContext.Default.AwakeStateFile);
        var loaded = AwakeJson.Read(path, new AwakeStateFile(), AwakeJsonContext.Default.AwakeStateFile);

        Assert.NotNull(loaded.Override);
        Assert.Equal("timed", loaded.Override.Mode);
        Assert.Equal(9999999L, loaded.Override.ExpiryEpochSeconds);
    }

    [Fact]
    public void AwakeStateFile_NullOverride_RoundTrips()
    {
        string path = TempFile("state2.json");
        AwakeJson.AtomicWrite(path, new AwakeStateFile(), AwakeJsonContext.Default.AwakeStateFile);
        var loaded = AwakeJson.Read(path, new AwakeStateFile(), AwakeJsonContext.Default.AwakeStateFile);
        Assert.Null(loaded.Override);
    }

    [Fact]
    public void AwakeSettings_IgnoresRetiredFields()
    {
        // Settings written before schedules were removed still carry the schedule defaults.
        string path = TempFile("legacy-settings.json");
        File.WriteAllText(path, """
            {
              "defaultAwakeMode": "screen-off",
              "defaultDurationMinutes": 45,
              "defaultScheduleStart": "08:00",
              "defaultScheduleEnd": "16:00",
              "defaultScheduleDays": [1, 2, 3]
            }
            """);

        var loaded = AwakeJson.Read(path, new AwakeSettings(), AwakeJsonContext.Default.AwakeSettings);

        Assert.Equal("screen-off", loaded.DefaultAwakeMode);
        Assert.Equal(45, loaded.DefaultDurationMinutes);
    }

    [Fact]
    public void Read_MalformedJson_ReturnsFallback()
    {
        string path = TempFile("broken.json");
        File.WriteAllText(path, "{ not json");

        var loaded = AwakeJson.Read(path, new AwakeStateFile(), AwakeJsonContext.Default.AwakeStateFile);

        Assert.Null(loaded.Override);
    }
}
