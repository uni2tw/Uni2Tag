using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class FileItemTests
{
    [Fact]
    public void Properties_FromPath()
    {
        var f = new FileItem(@"C:\music\01 song.mp3");
        Assert.Equal("01 song.mp3", f.Name);
        Assert.Equal("01 song", f.BaseName);
        Assert.Equal(".mp3", f.Extension);
        Assert.Equal(@"C:\music", f.Directory);
        Assert.False(f.IsChanged);
    }

    [Fact]
    public void IsChanged_FollowsNewName_AndRaisesEvents()
    {
        var f = new FileItem(@"C:\music\a.mp3");
        var raised = new List<string?>();
        f.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        f.NewName = "b.mp3";
        Assert.True(f.IsChanged);
        Assert.Contains(nameof(FileItem.IsChanged), raised);

        f.NewName = "a.mp3";
        Assert.False(f.IsChanged);
    }

    [Fact]
    public void Commit_RenamesFile_AndReturnsOldPath()
    {
        using var d = new TempDir();
        var path = d.File("a.mp3");
        File.WriteAllText(path, "x");
        var f = new FileItem(path) { NewName = "b.mp3" };

        var old = f.Commit();

        Assert.Equal(path, old);
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(d.File("b.mp3")));
        Assert.Equal("b.mp3", f.Name);
        Assert.False(f.IsChanged);
    }

    [Fact]
    public void Commit_WhenUnchanged_DoesNothing()
    {
        using var d = new TempDir();
        var path = d.File("a.mp3");
        File.WriteAllText(path, "x");
        var f = new FileItem(path);
        Assert.Null(f.Commit());
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Rebind_ResetsNewName()
    {
        var f = new FileItem(@"C:\m\a.mp3") { NewName = "zzz.mp3" };
        f.Rebind(@"C:\m\c.mp3");
        Assert.Equal("c.mp3", f.Name);
        Assert.Equal("c.mp3", f.NewName);
        Assert.False(f.IsChanged);
    }
}
