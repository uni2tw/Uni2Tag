namespace Uni2Tag.Services;

/// <summary>
/// Tag 編輯器各欄位的「連動」偏好：連動時，改一個檔案的該欄位會同步到同一批全部檔案。
/// 預設：作者、專輯作者、專輯、年、分類、碟數、作曲家、版權連動；碟號、備註預設只改這一首（可開啟連動）；曲目、編號沒有連動。
/// 使用者切換後會記住（存於 settings.json 的 TagLinks）。
/// </summary>
public static class TagLinkPrefs
{
    public static Dictionary<string, bool> Flags { get; set; } = new();

    /// <summary>連動沒有意義的欄位（全部檔案變成同一個曲目 / 編號）：沒有開關，永遠只改這一首，設定檔裡的殘留記錄也忽略。</summary>
    static readonly HashSet<string> NeverLinked = new() { "Track", "Title" };

    static readonly HashSet<string> DefaultOff = new() { "Comment", "Disc" };

    public static bool Get(string key) =>
        !NeverLinked.Contains(key) && (Flags.TryGetValue(key, out var v) ? v : !DefaultOff.Contains(key));

    public static void Set(string key, bool linked)
    {
        if (!NeverLinked.Contains(key)) Flags[key] = linked;
    }
}
