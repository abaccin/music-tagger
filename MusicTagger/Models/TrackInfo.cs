namespace MusicTagger.Models;

public class TrackInfo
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
        var safeTitle = SanitizeFileName(Title);
        var trackNum = TrackNumber.ToString("D2");
        var extension = Path.GetExtension(FilePath);
        return $"{trackNum} {safeTitle}{extension}";
    }

    private static string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("", fileName.Where(c => !invalidChars.Contains(c)));
        return sanitized.Trim();
    }
}
