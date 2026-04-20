using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class DiscogsArtServiceTests
{
    [Fact]
    public void Constructor_WithDefaultConfig_CreatesService()
    {
        using var service = new DiscogsArtService();
        service.Should().NotBeNull();
    }

    [Fact]
    public void Constructor_WithCustomConfig_CreatesService()
    {
        var config = new DiscogsClientConfig("test-token");
        using var service = new DiscogsArtService(config.AuthToken);
        service.Should().NotBeNull();
    }

    [Theory]
    [InlineData("Abbey Road", "Abbey Road", true)]
    [InlineData("Abbey Road", "abbey road", true)]
    [InlineData("Abbey Road", "The Beatles - Abbey Road", true)]
    [InlineData("Abbey Road", "Completely Different Album", false)]
    [InlineData("The Dark Side of the Moon", "Dark Side Of The Moon", true)]
    public void IsAlbumMatch_VariousInputs_ReturnsExpected(string expected, string actual, bool shouldMatch)
    {
        var method = typeof(DiscogsArtService).GetMethod("IsAlbumMatch", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        var result = (bool)method!.Invoke(null, [expected, actual])!;
        
        result.Should().Be(shouldMatch);
    }

    [Theory]
    [InlineData("Abbey Road", "abbey road")]
    [InlineData("The Dark Side Of The Moon!", "the dark side of the moon")]
    [InlineData("OK   Computer", "ok computer")]
    public void NormalizeForComparison_VariousInputs_NormalizesCorrectly(string input, string expected)
    {
        var method = typeof(DiscogsArtService).GetMethod("NormalizeForComparison", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        var result = (string)method!.Invoke(null, [input])!;
        
        result.Should().Be(expected);
    }

    [Fact(Skip = "Integration test - requires network access")]
    public async Task SearchAndDownloadAsync_WithValidArtistAlbum_ReturnsImage()
    {
        using var service = new DiscogsArtService();
        
        var result = await service.SearchAndDownloadAsync("The Beatles", "Abbey Road");
        
        result.Should().NotBeNull();
        result!.Value.data.Should().NotBeEmpty();
        result.Value.width.Should().BeGreaterThanOrEqualTo(500);
        result.Value.height.Should().BeGreaterThanOrEqualTo(500);
    }

    [Fact(Skip = "Integration test - requires network access")]
    public async Task SearchAndDownloadAsync_WithInvalidAlbum_ReturnsNull()
    {
        using var service = new DiscogsArtService();
        
        var result = await service.SearchAndDownloadAsync("NonExistent Artist XYZ", "NonExistent Album 123");
        
        result.Should().BeNull();
    }

    [Theory]
    [InlineData(600, 600, true)]   // Perfect square - album cover
    [InlineData(500, 500, true)]   // Square at min size
    [InlineData(595, 600, true)]   // Within 5% tolerance
    [InlineData(600, 595, true)]   // Within 5% tolerance  
    [InlineData(570, 600, true)]   // At 5% boundary (570/600 = 0.95)
    [InlineData(560, 600, false)]  // Beyond tolerance - likely CD photo
    [InlineData(400, 600, false)]  // Clearly rectangular
    [InlineData(0, 0, true)]       // Unknown dimensions - allow it
    public void IsLikelyAlbumCover_VariousAspectRatios_ReturnsExpected(int width, int height, bool expected)
    {
        var method = typeof(DiscogsArtService).GetMethod("IsLikelyAlbumCover", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        var image = new DiscogsApi.Image { Width = width, Height = height };
        var result = (bool)method!.Invoke(null, [image])!;
        
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("https://example.com/R-12345-medium-1234.jpg", true)]   // Contains "-medium-"
    [InlineData("https://example.com/R-12345_medium_1234.jpg", true)]   // Contains "_medium_"
    [InlineData("https://example.com/R-12345-1234.jpg", false)]          // Normal image URL
    [InlineData("https://example.com/cover.jpg", false)]                 // Normal cover URL
    [InlineData("", false)]                                              // Empty URL
    public void IsLikelyMediaScan_VariousUrls_ReturnsExpected(string url, bool expected)
    {
        var method = typeof(DiscogsArtService).GetMethod("IsLikelyMediaScan", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        var image = new DiscogsApi.Image { Uri = url };
        var result = (bool)method!.Invoke(null, [image])!;
        
        result.Should().Be(expected);
    }

    [Fact]
    public void HasWhiteCorners_WithWhiteCornerImage_ReturnsTrue()
    {
        var method = typeof(DiscogsArtService).GetMethod("HasWhiteCorners", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        // Create a 100x100 white image (simulating CD scan on white background)
        using var bitmap = new System.Drawing.Bitmap(100, 100);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
        {
            g.Clear(System.Drawing.Color.White);
            // Draw a circle in the center to simulate CD
            g.FillEllipse(System.Drawing.Brushes.Gray, 10, 10, 80, 80);
        }
        using var ms = new MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
        var imageData = ms.ToArray();
        
        var result = (bool)method!.Invoke(null, [imageData])!;
        
        result.Should().BeTrue();
    }

    [Fact]
    public void HasWhiteCorners_WithColoredCornerImage_ReturnsFalse()
    {
        var method = typeof(DiscogsArtService).GetMethod("HasWhiteCorners", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        // Create a 100x100 colored image (simulating album cover with full bleed artwork)
        using var bitmap = new System.Drawing.Bitmap(100, 100);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
        {
            g.Clear(System.Drawing.Color.DarkBlue);
        }
        using var ms = new MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
        var imageData = ms.ToArray();
        
        var result = (bool)method!.Invoke(null, [imageData])!;
        
        result.Should().BeFalse();
    }
}
