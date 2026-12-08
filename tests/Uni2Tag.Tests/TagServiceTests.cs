using TagLib;
using Uni2Tag.Services;
using Uni2Tag.Services.Tags;
using Xunit;

namespace Uni2Tag.Tests;

public class TagServiceTests : IDisposable
{
    public TagServiceTests()
    {
        Id3v1Writer.Mode = Id3v1Encoding.Latin1;
        LegacyTextDecoder.Mode = LegacyEncodingMode.Auto;
    }

    public void Dispose()
    {
        Id3v1Writer.Mode = Id3v1Encoding.Latin1;
        LegacyTextDecoder.Mode = LegacyEncodingMode.Auto;
    }

    static TagTypes OnDisk(string path)
    {
        using var f = TagLib.File.Create(path);
        return f.TagTypesOnDisk;
    }

    [Fact]
    public void IsAudio_ByExtension()
    {
        Assert.True(TagService.IsAudio("a.MP3"));
        Assert.True(TagService.IsAudio(@"C:\x\b.flac"));
        Assert.True(TagService.IsAudio("c.m4a"));
        Assert.False(TagService.IsAudio("d.txt"));
        Assert.False(TagService.IsAudio("noext"));
    }

    [Fact]
    public void ReadProperties_Cbr128()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        var (bitrate, duration, vbr) = TagService.ReadProperties(p);
        Assert.Equal(128, bitrate);
        Assert.True(duration > TimeSpan.Zero);
        Assert.False(vbr);
    }

    [Fact]
    public void Mp3_RoundTrip_AllFields_Utf8()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        var info = new AudioTagInfo
        {
            Track = 5, Title = "快樂天堂", Artist = "張三", Album = "滾石三十", Year = 2010, Genre = "Pop",
            Comment = "備註", Composer = "李四", Copyright = "(c) 版權", AlbumArtist = "合輯", Disc = 2, DiscCount = 3,
        };

        TagService.Write(p, info);
        var back = TagService.Read(p);

        Assert.Equal(info.Track, back.Track);
        Assert.Equal(info.Title, back.Title);
        Assert.Equal(info.Artist, back.Artist);
        Assert.Equal(info.Album, back.Album);
        Assert.Equal(info.Year, back.Year);
        Assert.Equal(info.Genre, back.Genre);
        Assert.Equal(info.Comment, back.Comment);
        Assert.Equal(info.Composer, back.Composer);
        Assert.Equal(info.Copyright, back.Copyright);
        Assert.Equal(info.AlbumArtist, back.AlbumArtist);
        Assert.Equal(info.Disc, back.Disc);
        Assert.Equal(info.DiscCount, back.DiscCount);
    }

    [Fact]
    public void Mp3_GeneralMode_ChineseRemovesId3v1()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        TagService.Write(p, new AudioTagInfo { Title = "快樂天堂" });
        Assert.Equal(TagTypes.Id3v2, OnDisk(p) & (TagTypes.Id3v1 | TagTypes.Id3v2));
    }

    [Fact]
    public void Mp3_Explicit_WritesV1AndV2Separately()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        var info = new AudioTagInfo
        {
            Title = "V2 Title", Artist = "V2 Artist",
            V1 = new AudioTagInfo { Title = "V1 Title", Artist = "V1 Artist", Track = 4 },
            WriteV1 = true, WriteV2 = true,
        };

        TagService.Write(p, info);
        var back = TagService.ReadFull(p);

        Assert.Equal(TagTypes.Id3v1 | TagTypes.Id3v2, OnDisk(p) & (TagTypes.Id3v1 | TagTypes.Id3v2));
        Assert.Equal("V2 Title", back.Title);
        Assert.NotNull(back.V1);
        Assert.Equal("V1 Title", back.V1!.Title);
        Assert.Equal("V1 Artist", back.V1.Artist);
        Assert.Equal(4u, back.V1.Track);
        Assert.True(back.HadV1);
    }

    [Fact]
    public void Mp3_Explicit_UncheckedTagIsRemoved()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        var info = new AudioTagInfo { Title = "T", V1 = new AudioTagInfo { Title = "T" } };
        TagService.Write(p, info);

        info.WriteV1 = false;
        TagService.Write(p, info);
        Assert.Equal(TagTypes.Id3v2, OnDisk(p) & (TagTypes.Id3v1 | TagTypes.Id3v2));

        info.WriteV1 = true; info.WriteV2 = false;
        TagService.Write(p, info);
        Assert.Equal(TagTypes.Id3v1, OnDisk(p) & (TagTypes.Id3v1 | TagTypes.Id3v2));
    }

    [Fact]
    public void Mp3_Id3v1_ChineseWithLatin1_IsRemovedWithWarning()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        var info = new AudioTagInfo { Title = "快樂天堂", V1 = new AudioTagInfo { Title = "快樂天堂" } };

        TagService.Write(p, info);

        Assert.NotNull(info.Warning);
        Assert.Equal(TagTypes.Id3v2, OnDisk(p) & (TagTypes.Id3v1 | TagTypes.Id3v2));
    }

    [Theory]
    [InlineData(Id3v1Encoding.Gbk, "滚石三十", 936)]
    [InlineData(Id3v1Encoding.Big5, "滾石三十", 950)]
    public void Mp3_Id3v1_ChineseBytesInChosenEncoding(Id3v1Encoding mode, string title, int codePage)
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        Id3v1Writer.Mode = mode;
        var info = new AudioTagInfo { Title = title, V1 = new AudioTagInfo { Title = title } };

        TagService.Write(p, info);

        Assert.Null(info.Warning);
        // ID3v1 在檔尾 128 位元組：TAG(3) + 標題(30) ...
        var bytes = System.IO.File.ReadAllBytes(p);
        var block = bytes[^128..];
        Assert.Equal("TAG", System.Text.Encoding.ASCII.GetString(block, 0, 3));
        var expected = System.Text.Encoding.GetEncoding(codePage).GetBytes(title);
        Assert.Equal(expected, block[3..(3 + expected.Length)]);

        // 以對應的舊式編碼讀回
        LegacyTextDecoder.Mode = mode == Id3v1Encoding.Gbk ? LegacyEncodingMode.Gbk : LegacyEncodingMode.Big5;
        Assert.Equal(title, TagService.ReadFull(p).V1!.Title);
    }

    [Fact]
    public void Mp3_Id3v1_LongChineseTitle_TruncatedOnCharacterBoundary()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        Id3v1Writer.Mode = Id3v1Encoding.Gbk;
        var title = new string('滚', 20);   // 40 位元組，超過 ID3v1 的 30
        TagService.Write(p, new AudioTagInfo { V1 = new AudioTagInfo { Title = title } });

        LegacyTextDecoder.Mode = LegacyEncodingMode.Gbk;
        Assert.Equal(new string('滚', 15), TagService.ReadFull(p).V1!.Title);
    }

    [Fact]
    public void Mp3_LegacyGbkId3v2Latin1_IsFixedOnRead()
    {
        using var d = new TempDir();
        var p = Synth.Mp3(d.File("a.mp3"));
        // 模擬舊 MP3：ID3v2.3、encoding=Latin-1，裡面其實放 GBK 位元組
        using (var f = TagLib.File.Create(p))
        {
            var gbk = System.Text.Encoding.GetEncoding(936).GetBytes("爱情是一场梦想与回忆");
            var v2 = (TagLib.Id3v2.Tag)f.GetTag(TagTypes.Id3v2, true);
            v2.Version = 3;
            var frame = new TagLib.Id3v2.TextInformationFrame(new ByteVector("TIT2"), StringType.Latin1)
            {
                Text = new[] { System.Text.Encoding.Latin1.GetString(gbk) },
            };
            v2.AddFrame(frame);
            TagLib.Id3v2.Tag.ForceDefaultVersion = false;
            try { f.Save(); }
            finally { TagLib.Id3v2.Tag.ForceDefaultVersion = true; }
        }

        Assert.Equal("爱情是一场梦想与回忆", TagService.Read(p).Title);
    }

    [Fact]
    public void Flac_RoundTrip_AndAdvancedFields()
    {
        using var d = new TempDir();
        var p = Synth.Flac(d.File("a.flac"));
        var info = new AudioTagInfo
        {
            Track = 2, Title = "歌名", Artist = "歌手", Album = "專輯", Year = 1999, Genre = "Rock",
            AlbumArtist = "合輯", Disc = 1, DiscCount = 2,
        };

        TagService.Write(p, info);
        var back = TagService.Read(p);

        Assert.Equal("歌名", back.Title);
        Assert.Equal("歌手", back.Artist);
        Assert.Equal("專輯", back.Album);
        Assert.Equal(1999u, back.Year);
        Assert.Equal(2u, back.Track);
        Assert.Equal("合輯", back.AlbumArtist);
        Assert.Equal(1u, back.Disc);
        Assert.Equal(2u, back.DiscCount);
        Assert.Null(TagService.ReadFull(p).V1);   // 非 MP3 沒有 ID3v1 / v2 分開編輯
    }

    [Fact]
    public void Read_CorruptFile_Throws()
    {
        using var d = new TempDir();
        var p = d.File("bad.mp3");
        System.IO.File.WriteAllBytes(p, new byte[] { 1, 2, 3 });
        Assert.ThrowsAny<Exception>(() => TagService.Read(p));
    }
}
