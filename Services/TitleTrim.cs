namespace Uni2Tag.Services;

/// <summary>「以檔名填入並消去前 N 字元」的純邏輯（對話框預覽與實際套用共用，方便測試）。</summary>
public static class TitleTrim
{
    static readonly char[] Separators = { ' ', '-', '_', '.' };

    /// <summary>消去前 n 個字元，再去掉剩下開頭的分隔符號（空白 - _ .）；名稱不比 n 長時維持原樣。</summary>
    public static string Apply(string name, int n)
    {
        if (n <= 0 || name.Length <= n) return name;
        var r = name[n..].TrimStart(Separators);
        return r.Length == 0 ? name : r;
    }

    /// <summary>所有名稱共同的前綴長度（少於兩個名稱時為 0）。</summary>
    public static int CommonPrefixLength(IReadOnlyList<string> names)
    {
        if (names.Count < 2) return 0;
        int n = 0;
        while (names.All(s => s.Length > n) && names.All(s => s[n] == names[0][n])) n++;
        return n;
    }
}
