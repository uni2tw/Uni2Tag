using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class WebSearchTests
{
    [Fact]
    public void BuildQuery_JoinsNonEmpty_TrimsAndCollapsesSpaces()
        => Assert.Equal("Armik Serenata Best  Of".Replace("  ", " "), WebSearch.BuildQuery(" Armik ", "Serenata", null, "Best   Of"));

    [Fact]
    public void BuildQuery_SkipsEmpty() => Assert.Equal("Serenata", WebSearch.BuildQuery("", "Serenata", "   "));

    [Fact]
    public void BuildQuery_AllEmpty_IsEmpty() => Assert.Equal("", WebSearch.BuildQuery("", null, "  "));

    [Fact]
    public void GoogleUrl_EncodesSpecialAndChinese()
    {
        Assert.Equal("https://www.google.com/search?q=a%20%26%20b%3Dc", WebSearch.GoogleUrl("a & b=c"));
        Assert.Equal("https://www.google.com/search?q=%E5%BF%AB%E6%A8%82%E5%A4%A9%E5%A0%82", WebSearch.GoogleUrl("快樂天堂"));
    }

    [Theory]
    [InlineData("file:///C:/Windows/system32/calc.exe")]
    [InlineData("calc.exe")]
    [InlineData("ftp://x/y")]
    public void Open_RejectsNonHttp(string url) => Assert.Throws<ArgumentException>(() => WebSearch.Open(url));
}
