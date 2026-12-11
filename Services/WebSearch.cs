using System.Diagnostics;

namespace Uni2Tag.Services;

/// <summary>用演出者 / 曲目 / 專輯組出網頁搜尋網址，並用預設瀏覽器開啟。</summary>
public static class WebSearch
{
    /// <summary>以空白串起非空的欄位（先去頭尾空白、內部連續空白縮成一個）；全空回傳空字串。</summary>
    public static string BuildQuery(params string?[] parts) =>
        string.Join(" ", parts
            .Select(p => string.Join(" ", (p ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(p => p.Length > 0));

    public static string GoogleUrl(string query) =>
        "https://www.google.com/search?q=" + Uri.EscapeDataString(query);

    /// <summary>用預設瀏覽器開啟網址（只允許 http / https）。</summary>
    public static void Open(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException("只能開啟 http / https 網址", nameof(url));
        Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
    }
}
