using System.Text;

namespace Uni2Tag.Services;

public enum LegacyEncodingMode { Auto, Gbk, Big5 }

/// <summary>
/// 舊式中文 Tag 的解碼修正。
/// 早年的 MP3 常把 GBK / Big5 位元組直接塞進標示為 Latin-1 的欄位（ID3v1、ID3v2 encoding=0）。
/// 做法：TagLib 以標準 Latin-1 讀出（可無損還原成原始位元組），這裡再把位元組依
/// UTF-8 → GBK / Big5 的順序重新解碼。已經是正確 Unicode 的文字（含非 Latin-1 字元）不會被動到。
/// </summary>
public static class LegacyTextDecoder
{
    static readonly Encoding Latin1 = Encoding.Latin1;
    static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);
    static readonly Encoding? StrictGbk = Create(936);
    static readonly Encoding? StrictBig5 = Create(950);

    public static LegacyEncodingMode Mode { get; set; } = LegacyEncodingMode.Auto;

    static Encoding? Create(int codePage)
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { return null; }
    }

    /// <summary>修正一段由 TagLib 以 Latin-1 讀出的文字；無法判斷時原樣回傳。</summary>
    public static string Fix(string? s)
    {
        if (string.IsNullOrEmpty(s)) return s ?? "";
        bool hasHigh = false;
        foreach (var c in s)
        {
            if (c > 0xFF) return s;       // 已含 Unicode 字元，代表標籤本身就是 Unicode
            if (c >= 0x80) hasHigh = true;
        }
        if (!hasHigh) return s;

        var bytes = Latin1.GetBytes(s);

        // 1) 嚴格 UTF-8（有人把 UTF-8 標成 Latin-1）
        var utf8 = TryDecode(StrictUtf8, bytes);
        if (utf8 != null && HasCjk(utf8)) return utf8;

        // 2) GBK / Big5
        switch (Mode)
        {
            case LegacyEncodingMode.Gbk: return Accept(TryDecode(StrictGbk, bytes), s);
            case LegacyEncodingMode.Big5: return Accept(TryDecode(StrictBig5, bytes), s);
        }

        var gbk = TryDecode(StrictGbk, bytes);
        var big5 = TryDecode(StrictBig5, bytes);
        if (gbk == null && big5 == null) return s;
        if (LooksWestern(bytes)) return s;  // 例如 "Zoë"、"Café"：保留原本的 Latin-1
        if (big5 == null) return Accept(gbk, s);
        if (gbk == null) return Accept(big5, s);

        // 先比常用字命中數；相同再比位元組分布；仍相同則偏向 Big5（繁體環境）
        int gh = CommonHits(gbk), bh = CommonHits(big5);
        if (gh != bh) return Accept(gh > bh ? gbk : big5, s);
        var (gScore, bScore) = Score(bytes);
        return Accept(gScore > bScore ? gbk : big5, s);
    }

    // 常用字（簡繁各一份，取聯集）：解碼結果含越多常用字，越可能是正確的編碼
    const string CommonSimplified =
        "的一是不了人我在有他这为之大来以个中上们到说国和地也子时道出而要于就下得可你年生自会那后能对着事其里所去行过家十用发天如然作方成者多日都三小军二无同么经法当起与好看学进种将还分此心前面又定见只主没公从" +
        "爱情梦想空雨风花月夜红蓝白黑泪笑哭歌唱听话念回路走飞鸟海山水火土金木星云雪春夏秋冬朋友孤独寂寞快乐幸福悲伤忧愁美丽永远时间世界人生命青岁记忆忘离开别再见相信希望未来昨今明早晚怎么什么谁哪样两三四五六七八九百千万们自己男女孩妈爸姐妹哥弟老师吻手眼睛头发脸声音光影彩虹桥门窗街城市乡村田野森林河流湖泊岛屿沙漠草原吹落飘摇舞动跳跃奔跑追逐寻找等待守护拥抱亲吻温柔甜蜜痛苦疼伤害恨怨怒恐惧怕醒睡幻真假对错善恶死";
    const string CommonTraditional =
        "的一是不了人我在有他這為之大來以個中上們到說國和地也子時道出而要於就下得可你年生自會那後能對著事其裡所去行過家十用發天如然作方成者多日都三小軍二無同麼經法當起與好看學進種將還分此心前面又定見只主沒公從" +
        "愛情夢想空雨風花月夜紅藍白黑淚笑哭歌唱聽話念回路走飛鳥海山水火土金木星雲雪春夏秋冬朋友孤獨寂寞快樂幸福悲傷憂愁美麗永遠時間世界人生命青歲記憶忘離開別再見相信希望未來昨今明早晚怎麼什麼誰哪樣兩三四五六七八九百千萬們自己男女孩媽爸姐妹哥弟老師吻手眼睛頭髮臉聲音光影彩虹橋門窗街城市鄉村田野森林河流湖泊島嶼沙漠草原吹落飄搖舞動跳躍奔跑追逐尋找等待守護擁抱親吻溫柔甜蜜痛苦疼傷害恨怨怒恐懼怕醒睡幻真假對錯善惡死";
    static readonly HashSet<char> Common = new((CommonSimplified + CommonTraditional));

    static int CommonHits(string s) => s.Count(Common.Contains);

    static string Accept(string? decoded, string original) =>
        decoded != null && HasCjk(decoded) ? decoded : original;

    static string? TryDecode(Encoding? enc, byte[] bytes)
    {
        if (enc == null) return null;
        try { return enc.GetString(bytes); }
        catch (DecoderFallbackException) { return null; }
    }

    static bool HasCjk(string s) => s.Any(c => c is >= '一' and <= '鿿');

    /// <summary>
    /// 兩碼字元的尾位元組若是 ASCII（40–7E）而前導位元組 ≥ E0，
    /// 比較像西歐重音字母（é、ö…）夾在英文字中，而不是 GBK / Big5。
    /// </summary>
    static bool LooksWestern(byte[] b)
    {
        for (int i = 0; i < b.Length - 1; i++)
        {
            if (b[i] >= 0xE0 && b[i + 1] is >= 0x40 and <= 0x7E) return true;
            if (b[i] >= 0x80) i++; // 跳過一個雙位元組字元
        }
        return false;
    }

    /// <summary>
    /// 兩種編碼都能合法解碼時，用位元組分布計分：
    /// GBK(GB2312 一級字)：前導 B0–D7、尾 A1–FE；Big5 常用字：前導 A4–C6、尾 40–7E 或 A1–FE。
    /// </summary>
    static (int Gbk, int Big5) Score(byte[] b)
    {
        int g = 0, k = 0;
        for (int i = 0; i < b.Length - 1; i++)
        {
            if (b[i] < 0x80) continue;
            byte lead = b[i], trail = b[i + 1];
            if (lead is >= 0xB0 and <= 0xD7 && trail >= 0xA1) g++;
            if (lead is >= 0xA4 and <= 0xC6 && (trail is >= 0x40 and <= 0x7E || trail >= 0xA1)) k++;
            i++;
        }
        return (g, k);
    }
}
