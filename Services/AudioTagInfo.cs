namespace Uni2Tag.Services;

/// <summary>Tag 編輯器使用的欄位集合。</summary>
public class AudioTagInfo
{
    public uint Track { get; set; }
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Album { get; set; } = "";
    public uint Year { get; set; }
    public string Genre { get; set; } = "";
    public string Comment { get; set; } = "";
    public string Composer { get; set; } = "";
    public string Copyright { get; set; } = "";
    /// <summary>專輯作者（ID3 TPE2、Vorbis ALBUMARTIST、MP4 aART）。</summary>
    public string AlbumArtist { get; set; } = "";
    /// <summary>碟號與總碟數（ID3 TPOS、Vorbis DISCNUMBER/DISCTOTAL、MP4 disk）；0 = 未設定。</summary>
    public uint Disc { get; set; }
    public uint DiscCount { get; set; }

    // ───── 僅 MP3（ID3）使用：v1 / v2 分開編輯 ─────

    /// <summary>
    /// ID3v1 的內容（只用 Track / Title / Artist / Album / Year / Genre / Comment）。
    /// 非 null 表示啟用 v1 / v2 分開編輯，此時本物件的其他欄位是 ID3v2 的內容。
    /// </summary>
    public AudioTagInfo? V1 { get; set; }

    /// <summary>讀取時檔案原本是否帶有 ID3v1（僅供預設勾選用）。</summary>
    public bool HadV1 { get; set; }

    /// <summary>存檔時是否寫入 ID3v1 / ID3v2；未勾選就從檔案移除該 Tag。</summary>
    public bool WriteV1 { get; set; } = true;
    public bool WriteV2 { get; set; } = true;

    /// <summary>寫入後的提醒（例如 ID3v1 含中文所以被移除）；呼叫端讀取後顯示。</summary>
    public string? Warning { get; set; }

    public AudioTagInfo Clone()
    {
        var c = (AudioTagInfo)MemberwiseClone();
        c.V1 = V1?.Clone();
        c.Warning = null;
        return c;
    }

    public void Map(Func<string, string> f)
    {
        Title = f(Title); Artist = f(Artist); Album = f(Album); Genre = f(Genre);
        Comment = f(Comment); Composer = f(Composer); Copyright = f(Copyright); AlbumArtist = f(AlbumArtist);
        V1?.Map(f);
    }
}
