using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Uni2Tag.Services;

/// <summary>檔名格式的一筆設定：名稱 + 範本（對應舊版 WhatName.ini 的 [ChgFF] 一行）。</summary>
public class FormatEntry
{
    public string Title { get; set; } = "";
    public string Format { get; set; } = "";
}

/// <summary>
/// 範本驅動的檔名格式。範本記號：
/// %T 曲目、%A 作者、%L 專輯、%Y 年份、%G 分類、%C 備註(前30字)、
/// %N 編號(兩位數)、%n 編號(原樣)、%I 清單流水號、
/// %O 原檔名開頭的數字（如 602）、%F 原檔名（不含副檔名）。
/// 範本為空字串 = 不變更檔名。
/// </summary>
public static class FilenameFormats
{
    const string Section = "ChgFF";

    static string IniPath => Path.Combine(AppSettings.Dir, "Uni2Tag.ini");

    /// <summary>舊版 WhatName.ini 的預設內容。</summary>
    public static List<FormatEntry> Defaults() => new()
    {
        new() { Title = "Title", Format = "%T" },
        new() { Title = "No. and Title", Format = "%N %T" },
        new() { Title = "No. - Title", Format = "%N - %T" },
        new() { Title = "Artist - No - Title", Format = "%A - %N - %T" },
        new() { Title = "Track為首簡單表示", Format = "%N Track%I" },
        new() { Title = "Various Artists", Format = "%N %T (%A)" },
        new() { Title = "原編號 - 曲目", Format = "%O - %T" },
        new() { Title = "原編號 曲目 (作者)", Format = "%O %T (%A)" },
        new() { Title = "不預設", Format = "" },
    };

    public static List<FormatEntry> Load()
    {
        try
        {
            if (!File.Exists(IniPath)) return Defaults();
            var list = new List<FormatEntry>();
            bool inSection = false;
            foreach (var raw in File.ReadAllLines(IniPath, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.StartsWith('[')) { inSection = line.Equals($"[{Section}]", StringComparison.OrdinalIgnoreCase); continue; }
                if (!inSection || line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line[..eq].Trim();
                if (list.Any(e => e.Title == key)) continue; // 重複的名稱取第一筆（同 TStringList.Values）
                list.Add(new FormatEntry { Title = key, Format = line[(eq + 1)..] });
            }
            return list.Count > 0 ? list : Defaults();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Defaults(); }
    }

    public static void Save(IEnumerable<FormatEntry> entries)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Dir);
            var sb = new StringBuilder();
            sb.Append($"[{Section}]\r\n");
            foreach (var e in entries.Where(e => !string.IsNullOrWhiteSpace(e.Title))
                                     .GroupBy(e => e.Title.Trim()).Select(g => g.First()))
                sb.Append(e.Title.Trim()).Append('=').Append(e.Format ?? "").Append("\r\n");
            File.WriteAllText(IniPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// 依範本與檔案產生新檔名；無法套用（空範本、需要 Tag 但不是音樂檔或讀取失敗、
    /// 範本沒有任何記號被替換、記號缺資料）時回傳原檔名。
    /// </summary>
    public static string Apply(string template, FileItem item, int index)
    {
        if (string.IsNullOrEmpty(template)) return item.Name;

        var s = template;

        // 只依原檔名的記號：%F 原檔名（不含副檔名）、%O 原檔名開頭的數字（如 602）
        var lead = Regex.Match(item.BaseName, @"^\d+").Value;
        s = s.Replace("%F", item.BaseName);
        if (lead != "") s = s.Replace("%O", lead);

        // 需要 Tag 的記號
        if (Regex.IsMatch(template, "%[TALGYCNn]"))
        {
            if (!TagService.IsAudio(item.FullPath)) return item.Name;

            AudioTagInfo t;
            try { t = TagService.Read(item.FullPath); }
            catch (Exception ex) when (ex is TagLib.CorruptFileException or TagLib.UnsupportedFormatException or IOException)
            { return item.Name; }

            s = s.Replace("%N", t.Track == 0 ? "" : t.Track.ToString("00"));
            s = s.Replace("%n", t.Track == 0 ? "" : t.Track.ToString());
            if (t.Title != "") s = s.Replace("%T", t.Title);
            if (t.Artist != "") s = s.Replace("%A", t.Artist);
            if (t.Album != "") s = s.Replace("%L", t.Album);
            if (t.Genre != "") s = s.Replace("%G", t.Genre);
            if (t.Year != 0) s = s.Replace("%Y", t.Year.ToString());
            if (t.Comment != "") s = s.Replace("%C", t.Comment.Length > 30 ? t.Comment[..30] : t.Comment);
        }
        s = s.Replace("%I", index.ToString());

        // 與舊版不同：資料缺漏導致記號沒被替換時（Tag 沒曲目、原檔名沒有數字…），
        // 保留原檔名，避免產生「%T.mp3」「%O - xx.mp3」這種檔名
        if (Regex.IsMatch(s, "%[TALGYCO]")) return item.Name;
        if (s == template) return item.Name;
        return Sanitize(s) + item.Extension;
    }

    static string Sanitize(string s)
    {
        var bad = Path.GetInvalidFileNameChars();
        return string.Concat(s.Select(c => bad.Contains(c) ? '_' : c)).Trim();
    }
}
