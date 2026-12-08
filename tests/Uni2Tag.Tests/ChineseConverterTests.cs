using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class ChineseConverterTests
{
    [Fact]
    public void ToTraditional_UsesTaiwanVocabulary()
    {
        Assert.Equal("軟體", ChineseConverter.ToTraditional("软件"));
        Assert.Equal("滾石三十", ChineseConverter.ToTraditional("滚石三十"));
    }

    [Fact]
    public void ToSimplified_Works()
    {
        // 繁→簡目前是逐字轉換（不做詞彙對應：軟體 → 软体，而非 软件）
        Assert.Equal("滚石三十", ChineseConverter.ToSimplified("滾石三十"));
        Assert.Equal("爱情", ChineseConverter.ToSimplified("愛情"));
    }

    [Fact]
    public void NonChinese_Unchanged()
    {
        Assert.Equal("Hello 123", ChineseConverter.ToTraditional("Hello 123"));
        Assert.Equal("Hello 123", ChineseConverter.ToSimplified("Hello 123"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NullOrEmpty_ReturnsEmpty(string? s)
    {
        Assert.Equal("", ChineseConverter.ToTraditional(s));
        Assert.Equal("", ChineseConverter.ToSimplified(s));
    }
}
