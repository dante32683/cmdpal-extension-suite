using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NpuTools.Common;

/// <summary>
/// Replaces a file's contents without leaving a partial file behind. Writes a uniquely named
/// temp file in the same folder, then moves it over the target. The temp file is deleted when
/// the write or the move fails.
/// </summary>
public static class AtomicFile
{
    /// <summary>Writes <paramref name="contents"/> to <paramref name="path"/>. Default encoding is UTF-8 without a byte-order mark.</summary>
    /// <exception cref="IOException">The target exists and <paramref name="overwrite"/> is false, or the move fails.</exception>
    public static void WriteAllText(string path, string contents, bool overwrite = true, Encoding? encoding = null)
    {
        string tmp = PrepareTempPath(path);
        try
        {
            File.WriteAllText(tmp, contents, encoding ?? DefaultEncoding);
            File.Move(tmp, path, overwrite);
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }
    }

    /// <inheritdoc cref="WriteAllText"/>
    public static async Task WriteAllTextAsync(string path, string contents, bool overwrite = true, Encoding? encoding = null, CancellationToken cancellationToken = default)
    {
        string tmp = PrepareTempPath(path);
        try
        {
            await File.WriteAllTextAsync(tmp, contents, encoding ?? DefaultEncoding, cancellationToken).ConfigureAwait(false);
            File.Move(tmp, path, overwrite);
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }
    }

    private static readonly Encoding DefaultEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static string PrepareTempPath(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        return $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
