using System.Text;
using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class LegacyTextDecoderTests : IDisposable
{
    public LegacyTextDecoderTests() => LegacyTextDecoder.Mode = LegacyEncodingMode.Auto;
    public void Dispose() => LegacyTextDecoder.Mode = LegacyEncodingMode.Auto;

    [Fact]
    public void NullAndEmpty_AreSafe()
    {
        Assert.Equal("", LegacyTextDecoder.Fix(null));
        Assert.Equal("", LegacyTextDecoder.Fix(""));
    }

    [Theory]
    [InlineData("Hello World")]
    [InlineData("01 - Track")]
    public void PlainAscii_Unchanged(string s) => Assert.Equal(s, LegacyTextDecoder.Fix(s));

    [Fact]
    public void RealUnicode_Unchanged() => Assert.Equal("快樂天堂", LegacyTextDecoder.Fix("快樂天堂"));

    [Theory]
    [InlineData("Café")]
    [InlineData("Zoë Keating")]
    public void WesternAccents_Preserved(string s) => Assert.Equal(s, LegacyTextDecoder.Fix(s));

    [Fact]
    public void GbkBytesReadAsLatin1_AreRecovered_InGbkMode()
    {
        LegacyTextDecoder.Mode = LegacyEncodingMode.Gbk;
        var mojibake = Synth.AsLatin1Mojibake("滚石三十周年精选", 936);
        Assert.Equal("滚石三十周年精选", LegacyTextDecoder.Fix(mojibake));
    }

    [Fact]
    public void Big5BytesReadAsLatin1_AreRecovered_InBig5Mode()
    {
        LegacyTextDecoder.Mode = LegacyEncodingMode.Big5;
        var mojibake = Synth.AsLatin1Mojibake("滾石三十週年精選", 950);
        Assert.Equal("滾石三十週年精選", LegacyTextDecoder.Fix(mojibake));
    }

    [Fact]
    public void Auto_DetectsGbk_ForSimplifiedText()
    {
        var mojibake = Synth.AsLatin1Mojibake("爱情是一场梦想与回忆", 936);
        Assert.Equal("爱情是一场梦想与回忆", LegacyTextDecoder.Fix(mojibake));
    }

    [Fact]
    public void Auto_DetectsBig5_ForTraditionalText()
    {
        var mojibake = Synth.AsLatin1Mojibake("愛情是一場夢想與回憶", 950);
        Assert.Equal("愛情是一場夢想與回憶", LegacyTextDecoder.Fix(mojibake));
    }

    [Fact]
    public void Utf8MislabeledAsLatin1_IsRecovered()
    {
        var mojibake = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes("快樂天堂"));
        Assert.Equal("快樂天堂", LegacyTextDecoder.Fix(mojibake));
    }
}
