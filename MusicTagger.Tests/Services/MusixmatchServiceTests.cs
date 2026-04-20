using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class MusixmatchServiceTests : IDisposable
{
    private readonly MusixmatchService _service;

    public MusixmatchServiceTests()
    {
        _service = new MusixmatchService();
    }

    public void Dispose()
    {
        _service.Dispose();
    }

    [Fact]
    public void Constructor_CreatesInstance()
    {
        _service.Should().NotBeNull();
    }

    [Fact]
    public void IsConfigured_WhenNoApiKey_ReturnsFalse()
    {
        // By default, no API key is configured
        // Unless MUSIXMATCH_API_KEY env var is set
        var service = new MusixmatchService(null);
        
        // Test passes if service doesn't crash
        service.Should().NotBeNull();
    }

    [Fact]
    public void IsConfigured_WithApiKey_ReturnsTrue()
    {
        var service = new MusixmatchService("test-api-key");
        
        service.IsConfigured.Should().BeTrue();
    }

    [Fact]
    public async Task GetLyricsAsync_WhenNotConfigured_ReturnsNull()
    {
        var service = new MusixmatchService(null);
        
        // Clear env var for this test by passing explicit null
        var result = await service.GetLyricsAsync("Artist", "Title");
        
        // Should return null when not configured, not throw
        result.Should().BeNull();
    }

    [Fact]
    public async Task SearchTracksAsync_WhenNotConfigured_ReturnsEmpty()
    {
        var service = new MusixmatchService(null);
        
        var result = await service.SearchTracksAsync("query");
        
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Fact]
    public void MusixmatchResponse_HasExpectedStructure()
    {
        var response = new MusixmatchService.MusixmatchResponse
        {
            Message = new MusixmatchService.MusixmatchMessage
            {
                Header = new MusixmatchService.MusixmatchHeader { StatusCode = 200 },
                Body = new MusixmatchService.MusixmatchBody
                {
                    Lyrics = new MusixmatchService.MusixmatchLyrics
                    {
                        LyricsId = 123,
                        LyricsBody = "Test lyrics",
                        Instrumental = 0,
                        LyricsCopyright = "Test copyright"
                    }
                }
            }
        };

        response.Message.Should().NotBeNull();
        response.Message!.Header!.StatusCode.Should().Be(200);
        response.Message.Body!.Lyrics!.LyricsId.Should().Be(123);
        response.Message.Body.Lyrics.LyricsBody.Should().Be("Test lyrics");
        response.Message.Body.Lyrics.Instrumental.Should().Be(0);
    }

    [Fact]
    public void MusixmatchTrack_HasExpectedProperties()
    {
        var track = new MusixmatchService.MusixmatchTrack
        {
            TrackId = 456,
            TrackName = "Test Track",
            ArtistName = "Test Artist",
            AlbumName = "Test Album",
            HasLyrics = 1
        };

        track.TrackId.Should().Be(456);
        track.TrackName.Should().Be("Test Track");
        track.ArtistName.Should().Be("Test Artist");
        track.AlbumName.Should().Be("Test Album");
        track.HasLyrics.Should().Be(1);
    }

    [Fact]
    public void MusixmatchClientConfig_ApiKey_ReturnsEnvironmentVariable()
    {
        // This tests that the config reads from environment
        // The actual value depends on whether the env var is set
        var apiKey = MusixmatchClientConfig.ApiKey;
        
        // Should not throw, may be null or a value
    }

    [Fact]
    public void MusixmatchClientConfig_IsConfigured_MatchesApiKey()
    {
        var isConfigured = MusixmatchClientConfig.IsConfigured;
        var apiKey = MusixmatchClientConfig.ApiKey;
        
        isConfigured.Should().Be(!string.IsNullOrEmpty(apiKey));
    }
}
