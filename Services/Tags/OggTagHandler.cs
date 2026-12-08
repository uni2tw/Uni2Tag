namespace Uni2Tag.Services.Tags;

/// <summary>Ogg 容器（Vorbis、Opus、Speex、Theora 音軌）：Vorbis Comment。.ogg / .oga / .opus 都走這裡。</summary>
public class OggTagHandler : XiphTagHandler
{
    public override bool CanHandle(TagLib.File file) => file is TagLib.Ogg.File;
}
