using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class TagLinkPrefsTests : IDisposable
{
    public TagLinkPrefsTests() => TagLinkPrefs.Flags = new();
    public void Dispose() => TagLinkPrefs.Flags = new();

    [Theory]
    [InlineData("Artist")]
    [InlineData("AlbumArtist")]
    [InlineData("Album")]
    [InlineData("Year")]
    [InlineData("Genre")]
    [InlineData("DiscCount")]
    [InlineData("Composer")]
    [InlineData("Copyright")]
    public void DefaultOn(string key) => Assert.True(TagLinkPrefs.Get(key));

    [Theory]
    [InlineData("Comment")]
    [InlineData("Disc")]
    public void DefaultOff(string key) => Assert.False(TagLinkPrefs.Get(key));

    [Theory]
    [InlineData("Track")]
    [InlineData("Title")]
    public void NeverLinked_EvenIfSettingsFileSaysOtherwise(string key)
    {
        TagLinkPrefs.Flags = new() { [key] = true };   // 設定檔裡的殘留記錄
        Assert.False(TagLinkPrefs.Get(key));
        TagLinkPrefs.Set(key, true);
        Assert.False(TagLinkPrefs.Get(key));
        Assert.Single(TagLinkPrefs.Flags);             // Set 沒有新增紀錄
    }

    [Fact]
    public void Set_OverridesDefault_AndIsRemembered()
    {
        TagLinkPrefs.Set("Artist", false);
        TagLinkPrefs.Set("Comment", true);
        Assert.False(TagLinkPrefs.Get("Artist"));
        Assert.True(TagLinkPrefs.Get("Comment"));
        Assert.False(TagLinkPrefs.Flags["Artist"]);
    }
}
