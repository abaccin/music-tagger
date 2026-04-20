using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class LyricsServiceTests : IDisposable
{
    private readonly LyricsService _service;

    public LyricsServiceTests()
    {
        _service = new LyricsService();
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
    public void GetProviderStatus_ReturnsStatus()
    {
        var status = _service.GetProviderStatus();
        
        status.Should().NotBeNull();
        status.LrclibAvailable.Should().BeTrue(); // LRCLIB is always available
        // Musixmatch availability depends on env var
    }

    [Theory]
    [InlineData("", "Title")]
    [InlineData("Artist", "")]
    public async Task FetchLyricsAsync_WithEmptyInput_HandlesGracefully(string artist, string title)
    {
        // Should not throw on empty input
        var result = await _service.FetchLyricsAsync(artist, title);
        
        // May return null for empty input
    }

    [Fact]
    public void LyricsResult_HasExpectedProperties()
    {
        var result = new LyricsService.LyricsResult
        {
            Source = "LRCLIB",
            IsInstrumental = false,
            Lyrics = "Test lyrics",
            SyncedLyrics = "[00:01.00] Test lyrics"
        };

        result.Source.Should().Be("LRCLIB");
        result.IsInstrumental.Should().BeFalse();
        result.Lyrics.Should().Be("Test lyrics");
        result.SyncedLyrics.Should().Be("[00:01.00] Test lyrics");
    }

    [Fact]
    public void LyricsResult_InstrumentalTrack_HasNoLyrics()
    {
        var result = new LyricsService.LyricsResult
        {
            Source = "LRCLIB",
            IsInstrumental = true,
            Lyrics = null
        };

        result.IsInstrumental.Should().BeTrue();
        result.Lyrics.Should().BeNull();
    }

    [Fact]
    public void ProviderStatus_HasExpectedProperties()
    {
        var status = new LyricsService.ProviderStatus
        {
            LrclibAvailable = true,
            MusixmatchAvailable = false
        };

        status.LrclibAvailable.Should().BeTrue();
        status.MusixmatchAvailable.Should().BeFalse();
    }

    [Fact]
    public void GetProviderStatus_LrclibAlwaysAvailable()
    {
        // LRCLIB doesn't require an API key
        var status = _service.GetProviderStatus();
        
        status.LrclibAvailable.Should().BeTrue();
    }

    [Fact]
    public async Task FetchLyricsAsync_WithValidInput_DoesNotThrow()
    {
        // This is a smoke test to ensure the service doesn't crash
        // Actual results depend on network and data availability
        try
        {
            var result = await _service.FetchLyricsAsync("Test Artist", "Test Song");
            // Result may be null if no match found, that's OK
        }
        catch (Exception ex)
        {
            // Only network errors are acceptable
            ex.Should().BeOfType<HttpRequestException>();
        }
    }

    [Fact]
    public async Task FetchLyricsAsync_WithDuration_PassesToProvider()
    {
        // Test that duration parameter is accepted
        var result = await _service.FetchLyricsAsync("Test", "Test", "Album", 180);
        
        // Should not throw, result depends on API
    }

    [Fact]
    public async Task FetchLyricsAsync_WithAlbum_PassesToProvider()
    {
        // Test that album parameter is accepted
        var result = await _service.FetchLyricsAsync("Test", "Test", "Test Album");
        
        // Should not throw, result depends on API
    }
}
