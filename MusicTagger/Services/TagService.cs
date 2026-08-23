using MusicTagger.Models;
using TagLib;
using TagLib.Id3v2;

namespace MusicTagger.Services;

public class TagService
{
    private static readonly string[] SupportedExtensions = [".mp3", ".flac"];

    public bool IsSupportedFile(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        return SupportedExtensions.Contains(ext);
    }

    public IEnumerable<string> GetAudioFiles(string folderPath, bool recursive = false)
    {
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        return Directory.EnumerateFiles(folderPath, "*.*", searchOption)
            .Where(IsSupportedFile);
    }

    public TrackInfo ReadTags(string filePath)
    {
        using var file = TagLib.File.Create(filePath);
        var tag = file.Tag;

        // Read lyrics from USLT frame for MP3 files
        var lyrics = ReadUsltLyrics(file) ?? tag.Lyrics ?? string.Empty;

        return new TrackInfo
        {
            FilePath = filePath,
            Title = tag.Title ?? Path.GetFileNameWithoutExtension(filePath),
            Artist = tag.FirstPerformer ?? string.Empty,
            AlbumArtist = tag.FirstAlbumArtist ?? tag.FirstPerformer ?? string.Empty,
            Album = tag.Album ?? string.Empty,
            TrackNumber = tag.Track,
            TrackCount = tag.TrackCount,
            DiscNumber = tag.Disc,
            DiscCount = tag.DiscCount,
            Year = tag.Year,
            Genre = tag.FirstGenre ?? string.Empty,
            Composer = tag.FirstComposer ?? string.Empty,
            Comment = tag.Comment ?? string.Empty,
            MusicBrainzTrackId = tag.MusicBrainzTrackId ?? string.Empty,
            MusicBrainzReleaseId = tag.MusicBrainzReleaseId ?? string.Empty,
            MusicBrainzArtistId = tag.MusicBrainzArtistId ?? string.Empty,
            Duration = file.Properties.Duration,
            HasEmbeddedArt = tag.Pictures.Length > 0,
            Lyrics = lyrics
        };
    }

    public void WriteTags(TrackInfo track)
    {
        using var file = TagLib.File.Create(track.FilePath);
        var tag = file.Tag;

        tag.Title = track.Title;
        tag.Performers = string.IsNullOrEmpty(track.Artist) ? [] : [track.Artist];
        tag.AlbumArtists = string.IsNullOrEmpty(track.AlbumArtist) ? [] : [track.AlbumArtist];
        tag.Album = track.Album;
        tag.Track = track.TrackNumber;
        tag.TrackCount = track.TrackCount;
        tag.Disc = track.DiscNumber;
        tag.DiscCount = track.DiscCount;
        tag.Year = track.Year;
        tag.Genres = string.IsNullOrEmpty(track.Genre) ? [] : [track.Genre];
        tag.Composers = string.IsNullOrEmpty(track.Composer) ? [] : [track.Composer];
        tag.Comment = "HPEvangelist";
        tag.MusicBrainzTrackId = track.MusicBrainzTrackId;
        tag.MusicBrainzReleaseId = track.MusicBrainzReleaseId;
        tag.MusicBrainzArtistId = track.MusicBrainzArtistId;
        
        if (!string.IsNullOrEmpty(track.Lyrics))
        {
            WriteUsltLyrics(file, track.Lyrics);
        }

        file.Save();
    }

    public void SetTag(string filePath, string tagName, string value)
    {
        using var file = TagLib.File.Create(filePath);
        var tag = file.Tag;

        switch (tagName.ToLowerInvariant())
        {
            case "title":
                tag.Title = value;
                break;
            case "artist":
                tag.Performers = [value];
                break;
            case "albumartist":
                tag.AlbumArtists = [value];
                break;
            case "album":
                tag.Album = value;
                break;
            case "track":
                if (uint.TryParse(value, out var trackNum))
                    tag.Track = trackNum;
                break;
            case "trackcount":
                if (uint.TryParse(value, out var trackCount))
                    tag.TrackCount = trackCount;
                break;
            case "disc":
                if (uint.TryParse(value, out var discNum))
                    tag.Disc = discNum;
                break;
            case "disccount":
                if (uint.TryParse(value, out var discCount))
                    tag.DiscCount = discCount;
                break;
            case "year":
                if (uint.TryParse(value, out var year))
                    tag.Year = year;
                break;
            case "genre":
                tag.Genres = [value];
                break;
            case "composer":
                tag.Composers = [value];
                break;
            case "comment":
                tag.Comment = "HPEvangelist";
                break;
            case "lyrics":
                WriteUsltLyrics(file, value);
                break;
            default:
                throw new ArgumentException($"Unknown tag: {tagName}");
        }

        file.Save();
    }

    public byte[]? GetEmbeddedArt(string filePath, out string? mimeType)
    {
        using var file = TagLib.File.Create(filePath);
        var picture = file.Tag.Pictures.FirstOrDefault(p => p.Type == PictureType.FrontCover)
                      ?? file.Tag.Pictures.FirstOrDefault();

        if (picture == null)
        {
            mimeType = null;
            return null;
        }

        mimeType = picture.MimeType;
        return picture.Data.Data;
    }

    public void SetEmbeddedArt(string filePath, byte[] imageData, string mimeType)
    {
        using var file = TagLib.File.Create(filePath);

        var picture = new Picture
        {
            Type = PictureType.FrontCover,
            MimeType = mimeType,
            Data = new ByteVector(imageData),
            Description = "Front Cover"
        };

        file.Tag.Pictures = [picture];
        file.Save();
    }

    public void RemoveEmbeddedArt(string filePath)
    {
        using var file = TagLib.File.Create(filePath);
        file.Tag.Pictures = [];
        file.Save();
    }

    public string? ReadLyrics(string filePath)
    {
        using var file = TagLib.File.Create(filePath);
        var lyrics = ReadUsltLyrics(file) ?? file.Tag.Lyrics;
        return string.IsNullOrWhiteSpace(lyrics) ? null : lyrics;
    }

    public void WriteLyrics(string filePath, string lyrics)
    {
        using var file = TagLib.File.Create(filePath);
        WriteUsltLyrics(file, lyrics);
        file.Save();
    }

    public bool HasLyrics(string filePath)
    {
        using var file = TagLib.File.Create(filePath);
        var lyrics = ReadUsltLyrics(file) ?? file.Tag.Lyrics;
        return !string.IsNullOrWhiteSpace(lyrics);
    }

    private static string? ReadUsltLyrics(TagLib.File file)
    {
        // Only read USLT from MP3 files (ID3v2)
        if (file.MimeType != "taglib/mp3")
            return null;
            
        if (file.GetTag(TagTypes.Id3v2) is not TagLib.Id3v2.Tag id3v2Tag)
            return null;

        var usltFrame = id3v2Tag.GetFrames<UnsynchronisedLyricsFrame>().FirstOrDefault();
        return usltFrame?.Text;
    }

    private static void WriteUsltLyrics(TagLib.File file, string lyrics)
    {
        // Use USLT frame for MP3 files, fallback to generic Lyrics for other formats
        if (file.MimeType == "taglib/mp3" && file.GetTag(TagTypes.Id3v2, true) is TagLib.Id3v2.Tag id3v2Tag)
        {
            // Remove existing USLT frames
            foreach (var frame in id3v2Tag.GetFrames<UnsynchronisedLyricsFrame>().ToList())
            {
                id3v2Tag.RemoveFrame(frame);
            }
            
            // Add new USLT frame
            var usltFrame = new UnsynchronisedLyricsFrame(string.Empty, "eng")
            {
                Text = lyrics
            };
            id3v2Tag.AddFrame(usltFrame);
        }
        else
        {
            // Use generic Lyrics property for FLAC, OGG, etc.
            file.Tag.Lyrics = lyrics;
        }
    }
}
