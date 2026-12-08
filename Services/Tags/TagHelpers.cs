namespace Uni2Tag.Services.Tags;

static class TagHelpers
{
    /// <summary>空字串 → 空陣列；否則視為單一值（目前不拆多值）。</summary>
    public static string[] Split(string s) =>
        string.IsNullOrWhiteSpace(s) ? Array.Empty<string>() : new[] { s };

    public static AudioTagInfo ReadAll(TagLib.Tag t, Func<string, string> text) => new()
    {
        Track = t.Track,
        Title = text(t.Title),
        Artist = text(t.JoinedPerformers),
        Album = text(t.Album),
        Year = t.Year,
        Genre = text(t.JoinedGenres),
        Comment = text(t.Comment),
        Composer = text(t.JoinedComposers),
        Copyright = text(t.Copyright),
        AlbumArtist = text(t.JoinedAlbumArtists),
        Disc = t.Disc,
        DiscCount = t.DiscCount,
    };

    public static void WriteAll(TagLib.Tag t, AudioTagInfo i)
    {
        t.Track = i.Track;
        t.Title = i.Title;
        t.Performers = Split(i.Artist);
        t.Album = i.Album;
        t.Year = i.Year;
        t.Genres = Split(i.Genre);
        t.Comment = i.Comment;
        t.Composers = Split(i.Composer);
        t.Copyright = i.Copyright;
        t.AlbumArtists = Split(i.AlbumArtist);
        t.Disc = i.Disc;
        t.DiscCount = i.DiscCount;
    }

    public static bool NeedsUnicode(AudioTagInfo i) =>
        new[] { i.Title, i.Artist, i.Album, i.Genre, i.Comment, i.Composer, i.Copyright, i.AlbumArtist }
            .Any(s => s.Any(c => c > 0xFF));
}
