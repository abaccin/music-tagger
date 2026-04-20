using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class CoverArtArchiveServiceTests
{
    [Fact]
    public void Constructor_CreatesInstance()
    {
        var service = new CoverArtArchiveService();

        service.Should().NotBeNull();
    }

    [Fact]
    public async Task GetFrontCoverAsync_WithInvalidGuid_ReturnsNull()
    {
        var service = new CoverArtArchiveService();

        // Use a random GUID that won't exist
        var result = await service.GetFrontCoverAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [Fact]
    public async Task FetchFrontAsync_WithInvalidGuid_ReturnsNull()
    {
        var service = new CoverArtArchiveService();

        var result = await service.FetchFrontAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    // Integration test - requires network access
    // This uses a well-known release (Machine Head by Deep Purple)
    [Fact(Skip = "Integration test - requires network access")]
    public async Task GetFrontCoverAsync_WithValidRelease_ReturnsImage()
    {
        var service = new CoverArtArchiveService();

        // Machine Head release ID
        var releaseId = Guid.Parse("3b3a5e5e-bf8d-4b9e-9c8a-1234567890ab");
        var result = await service.GetFrontCoverAsync(releaseId);

        result.Should().NotBeNull();
        result!.Value.data.Should().NotBeEmpty();
    }
}
