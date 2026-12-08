using TagLib;

namespace Uni2Tag.Services.Tags;

/// <summary>其他格式（APE、OGG、M4A、WMA…）的暫時處理：沿用 TagLib 的統一 Tag 介面。之後逐一換成專屬處理器。</summary>
public class GenericTagHandler : ITagHandler
{
    public bool CanHandle(TagLib.File file) => true;

    public AudioTagInfo Read(TagLib.File file) => TagHelpers.ReadAll(file.Tag, LegacyTextDecoder.Fix);

    public void Write(TagLib.File file, AudioTagInfo info)
    {
        TagHelpers.WriteAll(file.Tag, info);
        if (TagHelpers.NeedsUnicode(info)) file.RemoveTags(TagTypes.Id3v1);
    }
}
