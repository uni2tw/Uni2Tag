using TagLib;
using TagLib.Ogg;

namespace Uni2Tag.Services.Tags;

/// <summary>
/// 使用 Vorbis Comment（XiphComment）的格式共用邏輯：FLAC、Ogg Vorbis、Opus。
/// Vorbis Comment 規格就是 UTF-8，因此讀取不做 GBK / Big5 修正、寫入也沒有 ID3v1 要處理。
/// </summary>
public abstract class XiphTagHandler : ITagHandler
{
    public abstract bool CanHandle(TagLib.File file);

    public AudioTagInfo Read(TagLib.File file) =>
        TagHelpers.ReadAll(Xiph(file, create: false) ?? file.Tag, s => s ?? "");

    public void Write(TagLib.File file, AudioTagInfo info) =>
        TagHelpers.WriteAll(Xiph(file, create: true)!, info);

    static XiphComment? Xiph(TagLib.File file, bool create) =>
        file.GetTag(TagTypes.Xiph, create) as XiphComment;
}
