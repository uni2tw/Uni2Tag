using TagLib;
using Uni2Tag.Services.Tags;

namespace Uni2Tag.Services;

/// <summary>讀寫音訊檔 Tag 的入口：開檔後依檔案型別分派給對應的 <see cref="ITagHandler"/>。</summary>
public static class TagService
{
    public static readonly string[] AudioExtensions =
        { ".mp3", ".mpc", ".ogg", ".oga", ".opus", ".ape", ".m4a", ".m4b", ".flac", ".wma" };

    /// <summary>依序比對，最後的 Generic 是萬用後備。要支援新格式就在 Generic 前面加處理器。</summary>
    static readonly ITagHandler[] Handlers =
    {
        new Id3TagHandler(),
        new FlacTagHandler(),
        new OggTagHandler(),
        new Mp4TagHandler(),
        new ApeTagHandler(),
        new GenericTagHandler(),
    };

    static TagService()
    {
        // 以標準 Latin-1 讀取（可無損還原原始位元組），再由 LegacyTextDecoder 判斷 GBK / Big5 / UTF-8
        ByteVector.UseBrokenLatin1Behavior = false;
        // ID3v2 寫入：v2.4 + UTF-8
        TagLib.Id3v2.Tag.DefaultVersion = 4;
        TagLib.Id3v2.Tag.ForceDefaultVersion = true;
        TagLib.Id3v2.Tag.DefaultEncoding = StringType.UTF8;
    }

    public static bool IsAudio(string path) =>
        AudioExtensions.Contains(System.IO.Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    static ITagHandler HandlerFor(TagLib.File f) => Handlers.First(h => h.CanHandle(f));

    public static AudioTagInfo Read(string path)
    {
        using var f = TagLib.File.Create(path);
        return HandlerFor(f).Read(f);
    }

    /// <summary>
    /// Tag 編輯器用的讀取：MP3 會多帶 ID3v1 的內容（<see cref="AudioTagInfo.V1"/> 非 null），
    /// 其他格式與 <see cref="Read"/> 相同。
    /// </summary>
    public static AudioTagInfo ReadFull(string path)
    {
        using var f = TagLib.File.Create(path);
        var h = HandlerFor(f);
        return h is Id3TagHandler id3 ? id3.ReadFull(f) : h.Read(f);
    }

    /// <summary>
    /// 位元率、長度，以及是否 VBR。VBR 只認 MP3 的 Xing / VBRI 標頭（CBR 常見的 "Info" 標頭不算），
    /// 此時 Bitrate 是平均值，介面會在數字後加 +。其他格式不標示。
    /// </summary>
    public static (int Bitrate, TimeSpan Duration, bool IsVbr) ReadProperties(string path)
    {
        using var f = TagLib.File.Create(path);
        bool vbr = f.Properties.Codecs.OfType<TagLib.Mpeg.AudioHeader>()
            .Any(h => h.XingHeader.Present || h.VBRIHeader.Present);
        return (f.Properties.AudioBitrate, f.Properties.Duration, vbr);
    }

    public static void Write(string path, AudioTagInfo i)
    {
        using var f = TagLib.File.Create(path);
        // ID3v1 在 Save 時才轉成位元組：選了 GBK / Big5 就在這段期間換上對應的字串處理器，結束後還原
        var previous = TagLib.Id3v1.Tag.DefaultStringHandler;
        try
        {
            if (i.V1 != null && Id3v1Writer.Strict(Id3v1Writer.Mode) is { } enc)
                TagLib.Id3v1.Tag.DefaultStringHandler = new Id3v1Writer.CjkStringHandler(enc);
            HandlerFor(f).Write(f, i);
            f.Save();
        }
        finally { TagLib.Id3v1.Tag.DefaultStringHandler = previous; }
    }
}
