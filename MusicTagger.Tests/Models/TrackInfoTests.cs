using FluentAssertions;
using MusicTagger.Models;

namespace MusicTagger.Tests.Models;

public class TrackInfoTests
{
    [Fact]
    public void GetFormattedFileName_WithSingleDigitTrack_PadsWithZero()
    {
        var track = new TrackInfo
        {
            FilePath = @"C:\Music\track.mp3",
            Title = "Highway Star",
            TrackNumber = 1
        };

        var result = track.GetFormattedFileName();

        result.Should().Be("01 Highway Star.mp3");
    }

    [Fact]
    public void GetFormattedFileName_WithDoubleDigitTrack_NoExtraPadding()
    {
        var track = new TrackInfo
        {
            FilePath = @"C:\Music\track.flac",
            Title = "Space Truckin",
            TrackNumber = 12
        };

        var result = track.GetFormattedFileName();

        result.Should().Be("12 Space Truckin.flac");
    }

    [Fact]
    public void GetFormattedFileName_WithInvalidCharacters_SanitizesTitle()
    {
        var track = new TrackInfo
        {
            FilePath = @"C:\Music\track.mp3",
            Title = "What/Is:This*Song?",
            TrackNumber = 5
        };

        var result = track.GetFormattedFileName();

        result.Should().NotContain("/");
        result.Should().NotContain(":");
        result.Should().NotContain("*");
        result.Should().NotContain("?");
        result.Should().StartWith("05 ");
        result.Should().EndWith(".mp3");
    }

    [Fact]
    public void GetFormattedFileName_PreservesFileExtension()
    {
        var mp3Track = new TrackInfo { FilePath = @"C:\Music\song.mp3", Title = "Test", TrackNumber = 1 };
        var flacTrack = new TrackInfo { FilePath = @"C:\Music\song.flac", Title = "Test", TrackNumber = 1 };

        mp3Track.GetFormattedFileName().Should().EndWith(".mp3");
        flacTrack.GetFormattedFileName().Should().EndWith(".flac");
    }

    [Fact]
    public void DefaultValues_AreEmpty()
    {
        var track = new TrackInfo();

        track.FilePath.Should().BeEmpty();
        track.Title.Should().BeEmpty();
        track.Artist.Should().BeEmpty();
        track.Album.Should().BeEmpty();
        track.Genre.Should().BeEmpty();
        track.TrackNumber.Should().Be(0);
        track.Year.Should().Be(0);
        track.HasEmbeddedArt.Should().BeFalse();
        track.Lyrics.Should().BeEmpty();
        track.HasLyrics.Should().BeFalse();
    }

    [Fact]
    public void HasLyrics_WhenLyricsEmpty_ReturnsFalse()
    {
        var track = new TrackInfo { Lyrics = "" };
        
        track.HasLyrics.Should().BeFalse();
    }

    [Fact]
    public void HasLyrics_WhenLyricsWhitespace_ReturnsFalse()
    {
        var track = new TrackInfo { Lyrics = "   " };
        
        track.HasLyrics.Should().BeFalse();
    }

    [Fact]
    public void HasLyrics_WhenLyricsPresent_ReturnsTrue()
    {
        var track = new TrackInfo { Lyrics = "These are the lyrics" };
        
        track.HasLyrics.Should().BeTrue();
    }
}
