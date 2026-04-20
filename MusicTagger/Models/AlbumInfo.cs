namespace MusicTagger.Models;

public class AlbumInfo
{
    public string FolderPath { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public uint Year { get; set; }
    public string Genre { get; set; } = string.Empty;
    public string MusicBrainzReleaseId { get; set; } = string.Empty;
    public string MusicBrainzReleaseGroupId { get; set; } = string.Empty;
    public List<TrackInfo> Tracks { get; set; } = [];
    public byte[]? CoverArt { get; set; }
    public string? CoverArtMimeType { get; set; }

    public string GetFormattedFolderName()
    {
        var safeName = SanitizeFileName(StripDiscDesignation(Name));
        return Year > 0 ? $"{Year} {safeName}" : safeName;
    }

    private static string StripDiscDesignation(string name)
    {
        // Remove common disc designations from album names
        // Patterns: (Disc 1), (Cd 1), [Disc 1], [Cd 1], - Disc 1, Disc 1, CD1, etc.
        var patterns = new[]
        {
            @"\s*[\[\(](?:disc|cd)\s*\d+[\]\)]\s*$",  // (Disc 1), [Cd 2]
            @"\s*-\s*(?:disc|cd)\s*\d+\s*$",          // - Disc 1, - CD2
            @"\s+(?:disc|cd)\s*\d+\s*$"              // Disc 1, CD2 (at end with space before)
        };
        
        var result = name;
        foreach (var pattern in patterns)
        {
            result = System.Text.RegularExpressions.Regex.Replace(result, pattern, "", 
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        return result.Trim();
    }

    private static string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("", fileName.Where(c => !invalidChars.Contains(c)));
        // Collapse multiple spaces into one
        return System.Text.RegularExpressions.Regex.Replace(sanitized, @"\s+", " ").Trim();
    }

    public static AlbumInfo FromTracks(IEnumerable<TrackInfo> tracks, string folderPath)
    {
        var trackList = tracks.ToList();
        var firstTrack = trackList.FirstOrDefault();

        return new AlbumInfo
        {
            FolderPath = folderPath,
            Name = firstTrack?.Album ?? string.Empty,
            Artist = firstTrack?.AlbumArtist ?? firstTrack?.Artist ?? string.Empty,
            Year = firstTrack?.Year ?? 0,
            Genre = firstTrack?.Genre ?? string.Empty,
            MusicBrainzReleaseId = firstTrack?.MusicBrainzReleaseId ?? string.Empty,
            Tracks = trackList
        };
    }
}
