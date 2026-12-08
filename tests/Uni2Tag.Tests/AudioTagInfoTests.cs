using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class AudioTagInfoTests
{
    [Fact]
    public void Clone_IsDeep_ForV1()
    {
        var a = new AudioTagInfo { Title = "A", V1 = new AudioTagInfo { Title = "v1" }, Warning = "w" };
        var b = a.Clone();

        b.Title = "B";
        b.V1!.Title = "changed";

        Assert.Equal("A", a.Title);
        Assert.Equal("v1", a.V1!.Title);
        Assert.Null(b.Warning);
    }

    [Fact]
    public void Map_AppliesToTextFields_AndV1()
    {
        var a = new AudioTagInfo
        {
            Title = "t", Artist = "a", Album = "l", Genre = "g", Comment = "c", Composer = "m", Copyright = "r", AlbumArtist = "aa",
            V1 = new AudioTagInfo { Title = "t1" },
        };
        a.Map(s => s.ToUpperInvariant());
        Assert.Equal(new[] { "T", "A", "L", "G", "C", "M", "R", "AA" },
            new[] { a.Title, a.Artist, a.Album, a.Genre, a.Comment, a.Composer, a.Copyright, a.AlbumArtist });
        Assert.Equal("T1", a.V1!.Title);
    }
}
