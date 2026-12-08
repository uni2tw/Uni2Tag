using TagLib;

namespace Uni2Tag.Services.Tags;

/// <summary>
/// 使用 APE Tag（APEv2）的格式：Monkey's Audio（.ape）、Musepack（.mpc）。
/// APE Tag 文字是 UTF-8，因此有 APE Tag 時不做 GBK / Big5 修正。
/// 這類檔案檔尾常另帶 ID3v1：含中文時移除，避免舊播放器讀到問號。
/// 少數舊 .mpc 沒有 APE Tag、只有 ID3：此時視同 MP3，讀取做舊編碼修正。
/// </summary>
public class ApeTagHandler : ITagHandler
{
    public bool CanHandle(TagLib.File file) =>
        file is TagLib.MusePack.File or TagLib.Ape.File;

    public AudioTagInfo Read(TagLib.File file)
    {
        var ape = file.GetTag(TagTypes.Ape, false);
        return ape != null
            ? TagHelpers.ReadAll(ape, s => s ?? "")
            : TagHelpers.ReadAll(file.Tag, LegacyTextDecoder.Fix);
    }

    public void Write(TagLib.File file, AudioTagInfo info)
    {
        TagHelpers.WriteAll(file.GetTag(TagTypes.Ape, true)!, info);
        if (TagHelpers.NeedsUnicode(info)) file.RemoveTags(TagTypes.Id3v1);
    }
}
