using Uni2Tag.Services;
using Xunit;

namespace Uni2Tag.Tests;

public class FilenameFormatsTests
{
    static FileItem Mp3(TempDir d, string name, AudioTagInfo? tag = null)
    {
        var p = Synth.Mp3(d.File(name));
        if (tag != null) TagService.Write(p, tag);
        return new FileItem(p);
    }

    [Fact]
    public void EmptyTemplate_KeepsOriginalName()
    {
        using var d = new TempDir();
        var f = Mp3(d, "a.mp3");
        Assert.Equal("a.mp3", FilenameFormats.Apply("", f, 1));
    }

    [Fact]
    public void Tokens_FromTag()
    {
        using var d = new TempDir();
        var f = Mp3(d, "x.mp3", new AudioTagInfo
        {
            Track = 3, Title = "Song", Artist = "Band", Album = "Disc", Genre = "Pop", Year = 2010, Comment = "hi",
        });
        Assert.Equal("03 Song (Band).mp3", FilenameFormats.Apply("%N %T (%A)", f, 1));
        Assert.Equal("3 - Song.mp3", FilenameFormats.Apply("%n - %T", f, 1));
        Assert.Equal("Disc Pop 2010 hi.mp3", FilenameFormats.Apply("%L %G %Y %C", f, 1));
    }

    [Fact]
    public void Index_StartsFromGivenNumber()
    {
        using var d = new TempDir();
        var f = Mp3(d, "x.mp3", new AudioTagInfo { Track = 1, Title = "T" });
        Assert.Equal("01 Track7.mp3", FilenameFormats.Apply("%N Track%I", f, 7));
    }

    [Fact]
    public void Comment_TruncatedTo30Chars()
    {
        using var d = new TempDir();
        var f = Mp3(d, "x.mp3", new AudioTagInfo { Title = "T", Comment = new string('c', 50) });
        Assert.Equal(new string('c', 30) + ".mp3", FilenameFormats.Apply("%C", f, 1));
    }

    [Fact]
    public void OriginalNameTokens()
    {
        using var d = new TempDir();
        var f = Mp3(d, "602 old name.mp3");
        Assert.Equal("602 - new.mp3", FilenameFormats.Apply("%O - new", f, 1));
        Assert.Equal("[602 old name].mp3", FilenameFormats.Apply("[%F]", f, 1));
    }

    [Fact]
    public void MissingData_KeepsOriginalName()
    {
        using var d = new TempDir();
        // Tag 沒有曲目名稱 → %T 無法替換
        var noTitle = Mp3(d, "a.mp3", new AudioTagInfo { Artist = "Band" });
        Assert.Equal("a.mp3", FilenameFormats.Apply("%T (%A)", noTitle, 1));
        // 原檔名沒有開頭數字 → %O 無法替換
        var noLead = Mp3(d, "abc.mp3");
        Assert.Equal("abc.mp3", FilenameFormats.Apply("%O - x", noLead, 1));
    }

    [Fact]
    public void NonAudioFile_WithTagToken_KeepsOriginalName()
    {
        using var d = new TempDir();
        var p = d.File("note.txt");
        File.WriteAllText(p, "x");
        Assert.Equal("note.txt", FilenameFormats.Apply("%T", new FileItem(p), 1));
    }

    [Fact]
    public void CorruptAudioFile_KeepsOriginalName()
    {
        using var d = new TempDir();
        var p = d.File("bad.mp3");
        File.WriteAllBytes(p, new byte[] { 1, 2, 3, 4, 5 });
        Assert.Equal("bad.mp3", FilenameFormats.Apply("%T", new FileItem(p), 1));
    }

    [Fact]
    public void InvalidFileNameChars_AreReplaced()
    {
        using var d = new TempDir();
        var f = Mp3(d, "x.mp3", new AudioTagInfo { Title = "AC/DC: Live?" });
        var result = FilenameFormats.Apply("%T", f, 1);
        Assert.DoesNotContain(result, c => Path.GetInvalidFileNameChars().Contains(c));
        Assert.EndsWith(".mp3", result);
    }

    [Fact]
    public void ChineseTitle_Works()
    {
        using var d = new TempDir();
        var f = Mp3(d, "x.mp3", new AudioTagInfo { Track = 1, Title = "快樂天堂", Artist = "張三" });
        Assert.Equal("01 快樂天堂 (張三).mp3", FilenameFormats.Apply("%N %T (%A)", f, 1));
    }

    [Fact]
    public void Defaults_ContainNoPresetEntry()
    {
        var defaults = FilenameFormats.Defaults();
        Assert.Contains(defaults, e => e.Title == "不預設" && e.Format == "");
        Assert.Contains(defaults, e => e.Title == "Various Artists" && e.Format == "%N %T (%A)");
    }
}
