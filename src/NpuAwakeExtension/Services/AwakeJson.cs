using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NpuTools.Common;

namespace NpuTools.Awake.Services;

internal static class AwakeJson
{
    public static T Read<T>(string path, T fallback, JsonTypeInfo<T> typeInfo)
    {
        try
        {
            if (!File.Exists(path))
                return fallback;

            string raw = File.ReadAllText(path).Trim();
            return raw.Length == 0 ? fallback : JsonSerializer.Deserialize(raw, typeInfo) ?? fallback;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return fallback;
        }
    }

    public static void AtomicWrite<T>(string path, T value, JsonTypeInfo<T> typeInfo)
        => AtomicFile.WriteAllText(path, JsonSerializer.Serialize(value, typeInfo));
}
