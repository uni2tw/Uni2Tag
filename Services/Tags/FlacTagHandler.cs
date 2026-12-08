namespace Uni2Tag.Services.Tags;

/// <summary>FLAC。檔頭若另夾了 ID3v2（非標準但常見），不去動它，只讀寫 Vorbis Comment。</summary>
public class FlacTagHandler : XiphTagHandler
{
    public override bool CanHandle(TagLib.File file) => file is TagLib.Flac.File;
}
