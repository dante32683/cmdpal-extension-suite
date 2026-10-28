using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NpuTools.Common;
using Xunit;

namespace NpuTools.Tests;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"AtomicFileTests_{Guid.NewGuid():N}");

    public AtomicFileTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string TempFile(string name) => Path.Combine(_dir, name);

    [Fact]
    public void WriteAllText_WritesContent_CreatingParentFolder()
    {
        string path = Path.Combine(_dir, "nested", "state.json");

        AtomicFile.WriteAllText(path, "{\"ok\":true}");

        Assert.Equal("{\"ok\":true}", File.ReadAllText(path));
    }

    [Fact]
    public void WriteAllText_ReplacesExistingFile_WhenOverwriteIsTrue()
    {
        string path = TempFile("state.json");
        File.WriteAllText(path, "old");

        AtomicFile.WriteAllText(path, "new", overwrite: true);

        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void WriteAllText_Refuses_WhenOverwriteIsFalseAndFileExists()
    {
        string path = TempFile("note.md");
        File.WriteAllText(path, "original");

        Assert.Throws<IOException>(() => AtomicFile.WriteAllText(path, "replacement", overwrite: false));

        Assert.Equal("original", File.ReadAllText(path));
        Assert.Empty(TempFilesIn(_dir));
    }

    [Fact]
    public void WriteAllText_LeavesNoTempFile_AfterFailedMove()
    {
        string path = TempFile("index.json");
        File.WriteAllText(path, "original");

        Assert.ThrowsAny<IOException>(() => AtomicFile.WriteAllText(path, "replacement", overwrite: false));

        Assert.Equal(new[] { path }, Directory.GetFiles(_dir));
    }

    [Fact]
    public void WriteAllText_DefaultsToUtf8WithoutByteOrderMark()
    {
        string path = TempFile("plain.json");

        AtomicFile.WriteAllText(path, "caf\u00e9");

        byte[] bytes = File.ReadAllBytes(path);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        Assert.Equal("caf\u00e9", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void WriteAllText_UsesRequestedEncoding()
    {
        string path = TempFile("note-with-bom.md");

        AtomicFile.WriteAllText(path, "hello", encoding: Encoding.UTF8);

        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
    }

    [Fact]
    public async Task WriteAllTextAsync_WritesContent_AndReplacesExistingFile()
    {
        string path = TempFile("screenshots.json");
        File.WriteAllText(path, "old");

        await AtomicFile.WriteAllTextAsync(path, "new");

        Assert.Equal("new", File.ReadAllText(path));
        Assert.Empty(TempFilesIn(_dir));
    }

    [Fact]
    public async Task WriteAllTextAsync_Refuses_WhenOverwriteIsFalseAndFileExists_LeavingNoTempFile()
    {
        string path = TempFile("created.md");
        File.WriteAllText(path, "original");

        await Assert.ThrowsAnyAsync<IOException>(() => AtomicFile.WriteAllTextAsync(path, "replacement", overwrite: false));

        Assert.Equal(new[] { path }, Directory.GetFiles(_dir));
    }

    private static string[] TempFilesIn(string dir) => Directory.GetFiles(dir, "*.tmp");
}
