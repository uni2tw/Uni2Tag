using System.IO;
using System.Text.Json;

using Uni2Tag.Services.Tags;

namespace Uni2Tag.Services;

/// <summary>
/// 使用者設定（取代舊版寫在 HKLM 登錄檔的 LastPath / RDGFilter / CoBoxType）。
/// 存放於 %AppData%\Uni2Tag\settings.json，不需要系統管理員權限。
/// </summary>
public class AppSettings
{
    /// <summary>上次開啟的目錄。</summary>
    public string LastPath { get; set; } = "";

    /// <summary>過濾選項索引：0 ALL、1 MP3、2 MPC、3 OGG、4 APE、5 M4A。</summary>
    public int FilterIndex { get; set; } = 1;

    /// <summary>上次選用的檔名格式名稱（格式清單可編輯，所以存名稱而非索引）。</summary>
    public string FormatName { get; set; } = "";

    /// <summary>舊標籤（Latin-1 欄位中的 GBK / Big5）解碼方式：Auto / Gbk / Big5。</summary>
    public LegacyEncodingMode LegacyEncoding { get; set; } = LegacyEncodingMode.Auto;

    /// <summary>Tag 編輯器寫 ID3v1 時的編碼：Latin1（含中文會移除 v1）/ Gbk / Big5。</summary>
    public Id3v1Encoding Id3v1WriteEncoding { get; set; } = Id3v1Encoding.Latin1;

    /// <summary>Tag 編輯器各欄位的連動開關（欄位名稱 → 是否連動）；沒記錄的欄位用預設值。</summary>
    public Dictionary<string, bool> TagLinks { get; set; } = new();

    /// <summary>設定資料夾；可用環境變數 UNI2TAG_DATA 覆寫（測試用，避免動到使用者的設定）。</summary>
    public static string Dir { get; } = ResolveDir();

    static string ResolveDir()
    {
        if (Environment.GetEnvironmentVariable("UNI2TAG_DATA") is { Length: > 0 } custom) return custom;
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dir = Path.Combine(appData, "Uni2Tag");
        // 由舊名稱 WhatName 改名而來：第一次啟動時把舊設定搬過來（舊資料夾保留不動）
        try
        {
            var old = Path.Combine(appData, "WhatName");
            if (!Directory.Exists(dir) && Directory.Exists(old))
            {
                Directory.CreateDirectory(dir);
                foreach (var (from, to) in new[] { ("settings.json", "settings.json"), ("WhatName.ini", "Uni2Tag.ini") })
                {
                    var src = Path.Combine(old, from);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(dir, to));
                }
            }
        }
        catch { /* 搬移失敗就用預設值 */ }
        return dir;
    }

    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOpts) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
