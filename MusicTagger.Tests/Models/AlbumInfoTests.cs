using FluentAssertions;
using MusicTagger.Models;

namespace MusicTagger.Tests.Models;

public class AlbumInfoTests
{
    [Fact]
    public void GetFormattedFolderName_WithYear_ReturnsYearAndName()
    {
        var album = new AlbumInfo
        {
            Name = "Machine Head",
            Year = 1972
        };

        var result = album.GetFormattedFolderName();

        result.Should().Be("1972 Machine Head");
    }

    [Fact]
    public void GetFormattedFolderName_WithoutYear_ReturnsNameOnly()
    {
        var album = new AlbumInfo
        {
            Name = "Machine Head",
            Year = 0
        };

        var result = album.GetFormattedFolderName();

        result.Should().Be("Machine Head");
    }

    [Fact]
    public void GetFormattedFolderName_WithInvalidCharacters_SanitizesName()
    {
        var album = new AlbumInfo
        {
            Name = "Who Do We Think We Are?",
            Year = 1973
        };

        var result = album.GetFormattedFolderName();

        result.Should().NotContain("?");
        result.Should().StartWith("1973 ");
    }

    [Fact]
    public void FromTracks_ExtractsAlbumInfoFromFirstTrack()
    {
        var tracks = new List<TrackInfo>
        {
            new()
            {
                Album = "Machine Head",
                AlbumArtist = "Deep Purple",
                Year = 1972,
                Genre = "Hard Rock",
                MusicBrainzReleaseId = "abc-123"
            },
            new()
            {
                Album = "Machine Head",
                AlbumArtist = "Deep Purple",
                Year = 1972
            }
        };

        var album = AlbumInfo.FromTracks(tracks, @"C:\Music\Album");

        album.Name.Should().Be("Machine Head");
        album.Artist.Should().Be("Deep Purple");
        album.Year.Should().Be(1972);
        album.Genre.Should().Be("Hard Rock");
        album.MusicBrainzReleaseId.Should().Be("abc-123");
        album.FolderPath.Should().Be(@"C:\Music\Album");
        album.Tracks.Should().HaveCount(2);
    }

    [Fact]
    public void FromTracks_WithNoAlbumArtist_FallsBackToArtist()
    {
        var tracks = new List<TrackInfo>
        {
            new()
            {
                Album = "Test Album",
                Artist = "Test Artist",
                AlbumArtist = null!  // null triggers fallback
            }
        };

        var album = AlbumInfo.FromTracks(tracks, @"C:\Music");

        album.Artist.Should().Be("Test Artist");
    }

    [Fact]
    public void FromTracks_WithEmptyList_ReturnsEmptyAlbum()
    {
        var tracks = new List<TrackInfo>();

        var album = AlbumInfo.FromTracks(tracks, @"C:\Music");

        album.Name.Should().BeEmpty();
        album.Artist.Should().BeEmpty();
        album.Year.Should().Be(0);
        album.Tracks.Should().BeEmpty();
    }

    [Fact]
    public void DefaultValues_AreEmpty()
    {
        var album = new AlbumInfo();

        album.FolderPath.Should().BeEmpty();
        album.Name.Should().BeEmpty();
        album.Artist.Should().BeEmpty();
        album.Year.Should().Be(0);
        album.CoverArt.Should().BeNull();
        album.Tracks.Should().BeEmpty();
    }
}
