using System.Text;
using TagLib;

namespace Uni2Tag.Services.Tags;

/// <summary>ID3v1 文字的寫入編碼：標準 Latin-1，或舊式中文位元組（GBK / Big5，給舊播放器讀）。</summary>
public enum Id3v1Encoding { Latin1, Gbk, Big5 }

/// <summary>
/// ID3v1 規格只有 Latin-1，但早年中文播放器把 GBK / Big5 位元組直接塞進 ID3v1。
/// 這裡提供該寫法：選了 GBK / Big5 且欄位含中文時，以該編碼的位元組寫入（新播放器請讀 ID3v2）。
/// </summary>
public static class Id3v1Writer
{
    /// <summary>目前選用的 ID3v1 寫入編碼（由設定還原，Tag 編輯器可改）。</summary>
    public static Id3v1Encoding Mode { get; set; } = Id3v1Encoding.Latin1;

    static Id3v1Writer() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>無法編碼的字元會丟例外（用來判斷能不能寫），Latin-1 回傳 null。</summary>
    public static Encoding? Strict(Id3v1Encoding m) => m switch
    {
        Id3v1Encoding.Gbk => Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback),
        Id3v1Encoding.Big5 => Encoding.GetEncoding(950, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback),
        _ => null,
    };

    public static string Name(Id3v1Encoding m) => m switch
    {
        Id3v1Encoding.Gbk => "GBK",
        Id3v1Encoding.Big5 => "Big5",
        _ => "Latin-1",
    };

    public static bool CanEncode(Encoding e, string s)
    {
        try { e.GetBytes(s); return true; }
        catch (EncoderFallbackException) { return false; }
    }

    /// <summary>依位元組長度截斷（不會把一個中文字切成兩半）。ID3v1 欄位長度以位元組計。</summary>
    public static string TruncateBytes(Encoding e, string s, int maxBytes)
    {
        var sb = new StringBuilder();
        int used = 0;
        foreach (var ch in s)
        {
            int n = e.GetByteCount(ch.ToString());
            if (used + n > maxBytes) break;
            sb.Append(ch);
            used += n;
        }
        return sb.ToString();
    }

    /// <summary>TagLib 的 ID3v1 在 Save 時用它把字串轉成位元組。</summary>
    public sealed class CjkStringHandler : TagLib.Id3v1.StringHandler
    {
        readonly Encoding _enc;
        public CjkStringHandler(Encoding enc) => _enc = enc;
        public override ByteVector Render(string s) => new ByteVector(_enc.GetBytes(s ?? ""));
    }
}
