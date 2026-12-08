using System.Text;
using Uni2Tag.Services.Tags;
using Xunit;

namespace Uni2Tag.Tests;

public class Id3v1WriterTests
{
    [Fact]
    public void Strict_Latin1_IsNull_OthersNot()
    {
        Assert.Null(Id3v1Writer.Strict(Id3v1Encoding.Latin1));
        Assert.NotNull(Id3v1Writer.Strict(Id3v1Encoding.Gbk));
        Assert.NotNull(Id3v1Writer.Strict(Id3v1Encoding.Big5));
    }

    [Theory]
    [InlineData(Id3v1Encoding.Latin1, "Latin-1")]
    [InlineData(Id3v1Encoding.Gbk, "GBK")]
    [InlineData(Id3v1Encoding.Big5, "Big5")]
    public void Name(Id3v1Encoding e, string expected) => Assert.Equal(expected, Id3v1Writer.Name(e));

    [Fact]
    public void CanEncode_DetectsUnencodableChars()
    {
        var gbk = Id3v1Writer.Strict(Id3v1Encoding.Gbk)!;
        var big5 = Id3v1Writer.Strict(Id3v1Encoding.Big5)!;
        Assert.True(Id3v1Writer.CanEncode(gbk, "滚石"));
        Assert.True(Id3v1Writer.CanEncode(big5, "滾石"));
        Assert.False(Id3v1Writer.CanEncode(gbk, "😀"));
    }

    [Fact]
    public void TruncateBytes_NeverSplitsAChineseCharacter()
    {
        var gbk = Id3v1Writer.Strict(Id3v1Encoding.Gbk)!;
        // 每個中文字 2 位元組：5 位元組只容得下 2 個字
        Assert.Equal("滚石", Id3v1Writer.TruncateBytes(gbk, "滚石三十", 5));
        Assert.Equal("滚石三十", Id3v1Writer.TruncateBytes(gbk, "滚石三十", 8));
        Assert.Equal("ab滚", Id3v1Writer.TruncateBytes(gbk, "ab滚石", 5));
        Assert.Equal("", Id3v1Writer.TruncateBytes(gbk, "滚", 1));
    }

    [Fact]
    public void CjkStringHandler_RendersWithGivenEncoding()
    {
        var gbk = Id3v1Writer.Strict(Id3v1Encoding.Gbk)!;
        var bytes = new Id3v1Writer.CjkStringHandler(gbk).Render("滚石").Data;
        Assert.Equal(gbk.GetBytes("滚石"), bytes);
    }
}
