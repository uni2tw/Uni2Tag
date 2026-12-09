using System.IO;
using System.Text;
using System.Threading;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace Uni2Tag.Services;

/// <summary>
/// 壓縮檔（zip / 7z / rar）支援：解壓到暫存資料夾讓使用者編輯，編輯結果另外「輸出到資料夾」，
/// 不會寫回原壓縮檔（rar 本來就無法寫入，7z 需要外部程式）。
/// </summary>
public static class ArchiveService
{
    public static readonly string[] Extensions = { ".zip", ".7z", ".rar" };

    static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

    public static bool IsArchive(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    // ───── 暫存資料夾 ─────

    public static string TempRoot => Path.Combine(Path.GetTempPath(), "Uni2Tag", "arc");

    public static string NewTempDir()
    {
        var d = Path.Combine(TempRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    /// <summary>啟動時清掉上次當機或強制結束遺留的暫存資料夾（刪不掉的略過）。</summary>
    public static void CleanStaleTemp()
    {
        try
        {
            if (!Directory.Exists(TempRoot)) return;
            foreach (var d in Directory.EnumerateDirectories(TempRoot)) DeleteQuietly(d);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static void DeleteQuietly(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // ───── 解壓 ─────

    /// <summary>
    /// 壓縮檔內的檔名編碼：先試嚴格 UTF-8，不是的話當成舊式本機編碼（GBK / Big5，依「舊標籤編碼」設定判斷）。
    /// </summary>
    static string DecodeName(byte[] data, int offset, int length)
    {
        try { return StrictUtf8.GetString(data, offset, length); }
        catch (DecoderFallbackException) { return LegacyTextDecoder.Fix(Encoding.Latin1.GetString(data, offset, length)); }
    }

    /// <summary>
    /// 把壓縮檔全部解壓到 destDir（保留資料夾結構），回傳解出的檔案數。
    /// 路徑穿越（..）的項目會被略過；加密的壓縮檔丟出 <see cref="NotSupportedException"/>。
    /// </summary>
    public static int Extract(string archivePath, string destDir, IProgress<(int Done, int Total)>? progress, CancellationToken ct)
    {
        var options = new ReaderOptions { ArchiveEncoding = new ArchiveEncoding { CustomDecoder = DecodeName } };
        using var archive = ArchiveFactory.Open(archivePath, options);

        if (archive.Entries.Any(e => e.IsEncrypted))
            throw new NotSupportedException("這個壓縮檔有加密，目前不支援。");

        int total = archive.Entries.Count(e => !e.IsDirectory);
        var root = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        int done = 0;
        progress?.Report((0, total));

        using var reader = archive.ExtractAllEntries();
        while (reader.MoveToNextEntry())
        {
            ct.ThrowIfCancellationRequested();
            var entry = reader.Entry;
            var dest = SafeDestination(root, entry.Key);
            if (dest == null) continue;

            if (entry.IsDirectory)
            {
                Directory.CreateDirectory(dest);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            using (var src = reader.OpenEntryStream())
            using (var dst = File.Create(dest))
                src.CopyTo(dst);
            done++;
            progress?.Report((done, total));
        }
        return done;
    }

    /// <summary>
    /// 壓縮檔項目名稱轉成 root 底下的完整路徑；含 ".." 或最後落在 root 外面的回傳 null。
    /// 磁碟機代號、非法字元會被換成底線，所以絕對路徑也不會逃出 root。
    /// </summary>
    public static string? SafeDestination(string root, string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var clean = new List<string>();
        foreach (var part in key.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            if (part == "..") return null;
            clean.Add(SanitizeSegment(part));
        }
        if (clean.Count == 0) return null;

        var full = Path.GetFullPath(Path.Combine(root, Path.Combine(clean.ToArray())));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    static string SanitizeSegment(string s)
    {
        var bad = Path.GetInvalidFileNameChars();
        var r = string.Concat(s.Select(c => bad.Contains(c) ? '_' : c)).TrimEnd('.', ' ');
        return r.Length == 0 ? "_" : r;
    }

    // ───── 變更偵測與輸出 ─────

    /// <summary>資料夾內全部檔案的「相對路徑 → (大小, 修改時間)」，用來判斷暫存副本有沒有被編輯過。</summary>
    public static Dictionary<string, (long Length, DateTime Modified)> Snapshot(string dir)
    {
        var map = new Dictionary<string, (long, DateTime)>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(dir)) return map;
        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var info = new FileInfo(f);
            map[Path.GetRelativePath(dir, f)] = (info.Length, info.LastWriteTimeUtc);
        }
        return map;
    }

    public static bool IsModified(Dictionary<string, (long Length, DateTime Modified)> before, string dir)
    {
        var now = Snapshot(dir);
        if (now.Count != before.Count) return true;
        foreach (var (k, v) in now)
            if (!before.TryGetValue(k, out var old) || old != v) return true;
        return false;
    }

    /// <summary>目標資料夾已存在時，回傳加上「 (2)」「 (3)」…的不重複名稱。</summary>
    public static string UniqueDirectory(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path)) return path;
        for (int i = 2; ; i++)
        {
            var p = $"{path} ({i})";
            if (!Directory.Exists(p) && !File.Exists(p)) return p;
        }
    }

    /// <summary>把整個資料夾結構複製到 dst（同名檔案覆蓋），回傳複製的檔案數。</summary>
    public static int CopyTree(string src, string dst, IProgress<(int Done, int Total)>? progress, CancellationToken ct)
    {
        var files = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).ToList();
        Directory.CreateDirectory(dst);
        foreach (var d in Directory.EnumerateDirectories(src, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(dst, Path.GetRelativePath(src, d)));

        int done = 0;
        progress?.Report((0, files.Count));
        foreach (var f in files)
        {
            ct.ThrowIfCancellationRequested();
            var target = Path.Combine(dst, Path.GetRelativePath(src, f));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(f, target, true);
            done++;
            progress?.Report((done, files.Count));
        }
        return done;
    }
}
