using System.Text.Json.Serialization;

namespace NpuTools.Awake.Models;

internal sealed class AwakeSettings
{
    [JsonPropertyName("defaultAwakeMode")]
    public string DefaultAwakeMode { get; set; } = "indefinite";

    [JsonPropertyName("showSuccessToasts")]
    public bool ShowSuccessToasts { get; set; } = true;

    [JsonPropertyName("showLidNote")]
    public bool ShowLidNote { get; set; }

    [JsonPropertyName("defaultDurationMinutes")]
    public int DefaultDurationMinutes { get; set; } = 60;

    [JsonPropertyName("defaultUntilTime")]
    public string DefaultUntilTime { get; set; } = "17:00";
}

internal sealed class AwakeStateFile
{
    [JsonPropertyName("override")]
    public AwakeOverride? Override { get; set; }
}

internal sealed class AwakeOverride
{
    [JsonPropertyName("mode")]
    public string Mode { get; set; } = "indefinite";

    [JsonPropertyName("expiryEpochSeconds")]
    public long? ExpiryEpochSeconds { get; set; }
}

internal sealed class AwakeStatus
{
    public int? DaemonPid { get; init; }

    public AwakeOverride? Override { get; init; }
}
