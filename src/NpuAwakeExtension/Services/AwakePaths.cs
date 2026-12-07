using NpuTools.Common;

namespace NpuTools.Awake.Services;

internal static class AwakePaths
{
    public static string SupportDirectory => NpuPaths.EnsureSettingsDirectory("Awake").FullName;

    public static string StatePath => Path.Combine(SupportDirectory, "state.json");

    public static string SettingsPath => Path.Combine(SupportDirectory, "settings.json");

    public static string DaemonPidPath => Path.Combine(SupportDirectory, "daemon.pid");

    public static string StopFlagPath => Path.Combine(SupportDirectory, "stop.flag");

    // The package ships the keeper under Tools\ (NpuAwakeExtension.csproj, IncludeAwakeKeeper).
    public static string KeeperExePath => Path.Combine(AppContext.BaseDirectory, "Tools", "NpuAwakeKeeper.exe");
}
