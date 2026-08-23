using System.Text.RegularExpressions;

namespace MusicTagger.Models;

public partial class TrackInfo
{
    public string FilePath { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string AlbumArtist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public uint TrackNumber { get; set; }
    public uint TrackCount { get; set; }
    public uint DiscNumber { get; set; }
    public uint DiscCount { get; set; }
    public uint Year { get; set; }
    public string Genre { get; set; } = string.Empty;
    public string Composer { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public string MusicBrainzTrackId { get; set; } = string.Empty;
    public string MusicBrainzReleaseId { get; set; } = string.Empty;
    public string MusicBrainzArtistId { get; set; } = string.Empty;
    public TimeSpan Duration { get; set; }
    public bool HasEmbeddedArt { get; set; }
    public string Lyrics { get; set; } = string.Empty;
    public bool HasLyrics => !string.IsNullOrWhiteSpace(Lyrics);

    public string GetFormattedFileName()
    {
        var cleanTitle = StripLeadingTrackNumber(Title);
        var safeTitle = SanitizeFileName(cleanTitle);
        var trackNum = TrackNumber.ToString("D2");
        var extension = Path.GetExtension(FilePath);
        return $"{trackNum} {safeTitle}{extension}";
    }

    private static string StripLeadingTrackNumber(string title)
    {
        // Remove leading patterns like "01 - ", "01. ", "01 ", "1 - ", "01-", "1.", etc.
        var stripped = LeadingTrackNumberRegex().Replace(title, "");
        return stripped.Trim();
    }

    [GeneratedRegex(@"^\d{1,2}\s*[-.\)]?\s*")]
    private static partial Regex LeadingTrackNumberRegex();

    private static string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("", fileName.Where(c => !invalidChars.Contains(c)));
        return sanitized.Trim();
    }
}
