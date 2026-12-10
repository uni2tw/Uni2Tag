using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class TitleTrimTests
{
    [Theory]
    [InlineData("Armik - 01 - Serenata", 11, "Serenata")]      // 剩下的 "- " 也被去掉
    [InlineData("Armik - 01 - Serenata", 13, "Serenata")]
    [InlineData("Armik - 01 - Serenata", 8, "01 - Serenata")]
    [InlineData("Armik - 01 - Serenata", 0, "Armik - 01 - Serenata")]
    [InlineData("Short", 5, "Short")]                           // 不比 n 長 → 維持原樣
    [InlineData("Short", 9, "Short")]
    [InlineData("01 - - ", 2, "01 - - ")]                       // 消完剩下全是分隔符號 → 維持原樣
    public void Apply(string name, int n, string expected) => Assert.Equal(expected, TitleTrim.Apply(name, n));

    [Fact]
    public void CommonPrefixLength_UsesAllNames()
    {
        var names = new List<string> { "Armik - 01 - A", "Armik - 02 - B", "Armik - 10 - C" };
        Assert.Equal(8, TitleTrim.CommonPrefixLength(names));
    }

    [Fact]
    public void CommonPrefixLength_SingleOrEmpty_IsZero()
    {
        Assert.Equal(0, TitleTrim.CommonPrefixLength(new List<string>()));
        Assert.Equal(0, TitleTrim.CommonPrefixLength(new List<string> { "abc" }));
    }

    [Fact]
    public void CommonPrefixLength_StopsBeforeShortestName()
    {
        Assert.Equal(2, TitleTrim.CommonPrefixLength(new List<string> { "ab", "abc" }));
    }
}
