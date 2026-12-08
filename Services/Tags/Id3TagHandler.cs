using TagLib;

namespace Uni2Tag.Services.Tags;

/// <summary>
/// MP3（MPEG 音訊）：ID3v1 / ID3v2。讀取時修正 Latin-1 欄位裡的 GBK / Big5；寫入 ID3v2.4 UTF-8。
/// 兩種寫入模式：
/// 1) <see cref="AudioTagInfo.V1"/> 為 null（一般模式，例如單純轉換）：寫 ID3v2，ID3v1 含中文時移除。
/// 2) V1 非 null（Tag 編輯器的 ID3v1 / ID3v2 分頁）：v1 與 v2 各寫各的，沒勾選的從檔案移除。
/// </summary>
public class Id3TagHandler : ITagHandler
{
    public bool CanHandle(TagLib.File file) => file is TagLib.Mpeg.AudioFile;

    /// <summary>一般讀取：ID3v2 優先，沒有時退回 ID3v1（TagLib 的合併 Tag）。</summary>
    public AudioTagInfo Read(TagLib.File file) => TagHelpers.ReadAll(file.Tag, LegacyTextDecoder.Fix);

    /// <summary>編輯器讀取：在一般讀取之外，另帶 ID3v1 的內容。</summary>
    public AudioTagInfo ReadFull(TagLib.File file)
    {
        var info = Read(file);
        // TagLib 開檔時會在記憶體補出空的（甚至複製 v2 內容的）ID3v1，所以要看「磁碟上實際有沒有」
        bool onDisk = (file.TagTypesOnDisk & TagTypes.Id3v1) != 0;
        var v1 = onDisk ? file.GetTag(TagTypes.Id3v1, false) : null;
        info.HadV1 = v1 != null;
        info.V1 = v1 != null ? ReadV1(v1) : new AudioTagInfo();
        info.WriteV1 = info.HadV1;
        return info;
    }

    static AudioTagInfo ReadV1(TagLib.Tag t) => new()
    {
        Track = t.Track,
        Title = LegacyTextDecoder.Fix(t.Title),
        Artist = LegacyTextDecoder.Fix(t.JoinedPerformers),
        Album = LegacyTextDecoder.Fix(t.Album),
        Year = t.Year,
        Genre = t.JoinedGenres ?? "",
        Comment = LegacyTextDecoder.Fix(t.Comment),
    };

    public void Write(TagLib.File file, AudioTagInfo info)
    {
        if (info.V1 == null)
        {
            TagHelpers.WriteAll(file.Tag, info);
            // ID3v1 只能存 Latin-1：含中文等字元時寫進去會變成 "?"，因此直接移除 ID3v1（ID3v2 已是 UTF-8）
            if (TagHelpers.NeedsUnicode(info)) file.RemoveTags(TagTypes.Id3v1);
            return;
        }

        // ID3v2
        if (info.WriteV2) TagHelpers.WriteAll(file.GetTag(TagTypes.Id3v2, true)!, info);
        else file.RemoveTags(TagTypes.Id3v2);

        // ID3v1
        var v1 = info.V1;
        if (!info.WriteV1)
        {
            file.RemoveTags(TagTypes.Id3v1);
        }
        else
        {
            bool cjk = HasNonLatin1(v1);
            var enc = Id3v1Writer.Strict(Id3v1Writer.Mode);
            string title = v1.Title, artist = v1.Artist, album = v1.Album, comment = v1.Comment;

            if (cjk && enc == null)
            {
                file.RemoveTags(TagTypes.Id3v1);
                info.Warning = "ID3v1 含中文等 Latin-1 以外的字元，無法寫入（會變成 ?），已移除 ID3v1；" +
                               "要寫入可在 ID3v1 頁改選 GBK 或 Big5 編碼";
                return;
            }
            if (cjk && enc != null)
            {
                if (!new[] { title, artist, album, comment }.All(x => Id3v1Writer.CanEncode(enc, x)))
                {
                    file.RemoveTags(TagTypes.Id3v1);
                    info.Warning = $"ID3v1 含無法以 {Id3v1Writer.Name(Id3v1Writer.Mode)} 編碼的字元，已移除 ID3v1";
                    return;
                }
                // 欄位長度以位元組計：先在字元邊界截斷，避免 TagLib 補齊長度時把一個中文字切半
                title = Id3v1Writer.TruncateBytes(enc, title, 30);
                artist = Id3v1Writer.TruncateBytes(enc, artist, 30);
                album = Id3v1Writer.TruncateBytes(enc, album, 30);
                comment = Id3v1Writer.TruncateBytes(enc, comment, v1.Track != 0 ? 28 : 30);
            }

            var t = file.GetTag(TagTypes.Id3v1, true)!;
            t.Track = v1.Track;
            t.Title = title;
            t.Performers = TagHelpers.Split(artist);
            t.Album = album;
            t.Year = v1.Year;
            t.Genres = TagHelpers.Split(v1.Genre);
            t.Comment = comment;
        }
    }

    static bool HasNonLatin1(AudioTagInfo i) =>
        new[] { i.Title, i.Artist, i.Album, i.Comment }.Any(s => s.Any(c => c > 0xFF));
}
