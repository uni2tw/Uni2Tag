using System.IO.Compression;
using System.Text;
using System.Threading;
using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class ArchiveServiceTests : IDisposable
{
    public ArchiveServiceTests() => LegacyTextDecoder.Mode = LegacyEncodingMode.Auto;
    public void Dispose() => LegacyTextDecoder.Mode = LegacyEncodingMode.Auto;

    static string MakeZip(string path, Action<ZipArchive> fill, Encoding? nameEncoding = null)
    {
        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create, false, nameEncoding);
        fill(zip);
        return path;
    }

    static void Add(ZipArchive zip, string name, string content)
    {
        var e = zip.CreateEntry(name);
        using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
        w.Write(content);
    }

    [Theory]
    [InlineData("a.zip", true)]
    [InlineData("a.ZIP", true)]
    [InlineData("a.7z", true)]
    [InlineData("a.rar", true)]
    [InlineData("a.mp3", false)]
    [InlineData("a.zipx", false)]
    [InlineData("zip", false)]
    public void IsArchive(string name, bool expected) => Assert.Equal(expected, ArchiveService.IsArchive(name));

    [Fact]
    public void Extract_Zip_KeepsFolderStructure_AndReportsProgress()
    {
        using var d = new TempDir();
        var zip = MakeZip(d.File("a.zip"), z =>
        {
            Add(z, "01 song.mp3", "one");
            Add(z, "CD2/02 song.mp3", "two");
            Add(z, "CD2/deep/cover.jpg", "img");
        });
        var dest = d.File("out");
        var reports = new List<(int, int)>();

        int n = ArchiveService.Extract(zip, dest, new Progress<(int, int)>(p => reports.Add(p)), CancellationToken.None);

        Assert.Equal(3, n);
        Assert.Equal("one", File.ReadAllText(Path.Combine(dest, "01 song.mp3")));
        Assert.Equal("two", File.ReadAllText(Path.Combine(dest, "CD2", "02 song.mp3")));
        Assert.True(File.Exists(Path.Combine(dest, "CD2", "deep", "cover.jpg")));
    }

    [Fact]
    public void Extract_Utf8ChineseNames()
    {
        using var d = new TempDir();
        var zip = MakeZip(d.File("a.zip"), z => Add(z, "滾石三十/01 快樂天堂.mp3", "x"));
        var dest = d.File("out");

        ArchiveService.Extract(zip, dest, null, CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(dest, "滾石三十", "01 快樂天堂.mp3")));
    }

    [Theory]
    [InlineData(936, "滚石三十周年/01 爱情是一场梦想.mp3", "滚石三十周年", "01 爱情是一场梦想.mp3")]
    [InlineData(950, "滾石三十週年/01 愛情是一場夢想.mp3", "滾石三十週年", "01 愛情是一場夢想.mp3")]
    public void Extract_LegacyGbkAndBig5Names_AreDecoded(int codePage, string entryName, string folder, string file)
    {
        using var d = new TempDir();
        // 舊式 zip：檔名直接以 GBK / Big5 位元組存，沒有 UTF-8 旗標
        var zip = MakeZip(d.File("a.zip"), z => Add(z, entryName, "x"), Encoding.GetEncoding(codePage));
        var dest = d.File("out");

        ArchiveService.Extract(zip, dest, null, CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(dest, folder, file)),
            "實際解出：" + string.Join(" | ", Directory.EnumerateFileSystemEntries(dest, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(dest, p))));
    }

    [Fact]
    public void Extract_PathTraversalEntries_AreSkipped()
    {
        using var d = new TempDir();
        var zip = MakeZip(d.File("evil.zip"), z =>
        {
            Add(z, "../outside.txt", "bad");
            Add(z, "sub/../../outside2.txt", "bad");
            Add(z, "ok.txt", "fine");
        });
        var dest = Path.Combine(d.Path, "out", "inner");

        int n = ArchiveService.Extract(zip, dest, null, CancellationToken.None);

        Assert.Equal(1, n);
        Assert.True(File.Exists(Path.Combine(dest, "ok.txt")));
        Assert.False(File.Exists(Path.Combine(d.Path, "out", "outside.txt")));
        Assert.False(File.Exists(Path.Combine(d.Path, "outside2.txt")));
        Assert.False(File.Exists(Path.Combine(d.Path, "out", "outside2.txt")));
    }

    [Fact]
    public void Extract_Cancelled_Throws()
    {
        using var d = new TempDir();
        var zip = MakeZip(d.File("a.zip"), z => { Add(z, "a.txt", "1"); Add(z, "b.txt", "2"); });
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => ArchiveService.Extract(zip, d.File("out"), null, cts.Token));
    }

    [Fact]
    public void Extract_NotAnArchive_Throws()
    {
        using var d = new TempDir();
        var p = d.File("fake.zip");
        File.WriteAllText(p, "this is not a zip");
        Assert.ThrowsAny<Exception>(() => ArchiveService.Extract(p, d.File("out"), null, CancellationToken.None));
    }

    [Theory]
    [InlineData("a.txt", "a.txt")]
    [InlineData("dir/a.txt", @"dir\a.txt")]
    [InlineData(@"dir\sub\a.txt", @"dir\sub\a.txt")]
    [InlineData("./a.txt", "a.txt")]
    [InlineData("C:/Windows/evil.txt", @"C_\Windows\evil.txt")]   // 磁碟機代號不能讓檔案逃出
    [InlineData("a?b*.txt", "a_b_.txt")]
    public void SafeDestination_StaysInsideRoot(string key, string expectedRelative)
    {
        var root = Path.Combine(Path.GetTempPath(), "u2root") + Path.DirectorySeparatorChar;
        var r = ArchiveService.SafeDestination(root, key);
        Assert.Equal(Path.GetFullPath(Path.Combine(root, expectedRelative)), r);
    }

    [Theory]
    [InlineData("../a.txt")]
    [InlineData("a/../../b.txt")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("./")]
    [InlineData(null)]
    public void SafeDestination_RejectsUnsafeOrEmpty(string? key)
    {
        var root = Path.Combine(Path.GetTempPath(), "u2root") + Path.DirectorySeparatorChar;
        Assert.Null(ArchiveService.SafeDestination(root, key));
    }

    [Fact]
    public void Snapshot_DetectsEditsRenamesAndNewFiles()
    {
        using var d = new TempDir();
        File.WriteAllText(d.File("a.txt"), "1");
        Directory.CreateDirectory(d.File("sub"));
        File.WriteAllText(Path.Combine(d.File("sub"), "b.txt"), "2");

        var snap = ArchiveService.Snapshot(d.Path);
        Assert.False(ArchiveService.IsModified(snap, d.Path));

        File.WriteAllText(d.File("a.txt"), "changed content");               // 內容變
        Assert.True(ArchiveService.IsModified(snap, d.Path));

        snap = ArchiveService.Snapshot(d.Path);
        File.Move(d.File("a.txt"), d.File("renamed.txt"));                    // 改名
        Assert.True(ArchiveService.IsModified(snap, d.Path));

        snap = ArchiveService.Snapshot(d.Path);
        File.WriteAllText(d.File("new.txt"), "n");                             // 新增
        Assert.True(ArchiveService.IsModified(snap, d.Path));

        snap = ArchiveService.Snapshot(d.Path);
        File.Delete(d.File("new.txt"));                                        // 刪除
        Assert.True(ArchiveService.IsModified(snap, d.Path));
    }

    [Fact]
    public void UniqueDirectory_AddsSuffixWhenTaken()
    {
        using var d = new TempDir();
        var p = d.File("album");
        Assert.Equal(p, ArchiveService.UniqueDirectory(p));
        Directory.CreateDirectory(p);
        Assert.Equal(p + " (2)", ArchiveService.UniqueDirectory(p));
        Directory.CreateDirectory(p + " (2)");
        Assert.Equal(p + " (3)", ArchiveService.UniqueDirectory(p));
    }

    [Fact]
    public void CopyTree_CopiesStructure_AndOverwrites()
    {
        using var d = new TempDir();
        Directory.CreateDirectory(d.File(@"src\CD2"));
        File.WriteAllText(d.File(@"src\a.txt"), "new");
        File.WriteAllText(d.File(@"src\CD2\b.txt"), "b");
        Directory.CreateDirectory(d.File(@"src\empty"));
        Directory.CreateDirectory(d.File("dst"));
        File.WriteAllText(d.File(@"dst\a.txt"), "old");

        int n = ArchiveService.CopyTree(d.File("src"), d.File("dst"), null, CancellationToken.None);

        Assert.Equal(2, n);
        Assert.Equal("new", File.ReadAllText(d.File(@"dst\a.txt")));
        Assert.Equal("b", File.ReadAllText(d.File(@"dst\CD2\b.txt")));
        Assert.True(Directory.Exists(d.File(@"dst\empty")));
    }

    [Fact]
    public void TempDir_CreateAndClean()
    {
        var t = ArchiveService.NewTempDir();
        Assert.True(Directory.Exists(t));
        File.WriteAllText(Path.Combine(t, "x.txt"), "x");
        ArchiveService.DeleteQuietly(t);
        Assert.False(Directory.Exists(t));
        ArchiveService.DeleteQuietly(t);   // 不存在也不會丟例外
    }
}
