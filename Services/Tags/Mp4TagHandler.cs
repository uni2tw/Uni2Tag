using TagLib;

namespace Uni2Tag.Services.Tags;

/// <summary>
/// MP4 容器（.m4a / .m4b / .mp4）：iTunes 風格 atoms（moov/udta/meta/ilst）。
/// atom 內文字本來就是 UTF-8，因此不做 GBK / Big5 修正，也沒有 ID3v1 要處理。
/// </summary>
public class Mp4TagHandler : ITagHandler
{
    public bool CanHandle(TagLib.File file) => file is TagLib.Mpeg4.File;

    public AudioTagInfo Read(TagLib.File file) =>
        TagHelpers.ReadAll(Apple(file, create: false) ?? file.Tag, s => s ?? "");

    public void Write(TagLib.File file, AudioTagInfo info) =>
        TagHelpers.WriteAll(Apple(file, create: true)!, info);

    static TagLib.Tag? Apple(TagLib.File file, bool create) => file.GetTag(TagTypes.Apple, create);
}
