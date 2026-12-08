using System.IO;
using OpenCCNET;

namespace Uni2Tag.Services;

/// <summary>繁簡轉換（OpenCC，詞彙級）。</summary>
public static class ChineseConverter
{
    static ChineseConverter() =>
        ZhConverter.Initialize(dictionaryDirectory: Path.Combine(AppContext.BaseDirectory, "Dictionary"), jiebaResourceDirectory: Path.Combine(AppContext.BaseDirectory, "JiebaResource"));

    public static string ToTraditional(string? s) =>
        string.IsNullOrEmpty(s) ? string.Empty : ZhConverter.HansToTW(s, true);

    public static string ToSimplified(string? s) =>
        string.IsNullOrEmpty(s) ? string.Empty : ZhConverter.HantToHans(s);
}
