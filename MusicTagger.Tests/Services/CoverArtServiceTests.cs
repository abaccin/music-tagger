using FluentAssertions;
using MusicTagger.Services;
using System.Drawing;
using System.Drawing.Imaging;

namespace MusicTagger.Tests.Services;

public class CoverArtServiceTests : IDisposable
{
    private readonly string _testFolder;
    private readonly TagService _tagService;
    private readonly CoverArtService _coverArtService;

    public CoverArtServiceTests()
    {
        _testFolder = Path.Combine(Path.GetTempPath(), $"MusicTaggerTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testFolder);
        _tagService = new TagService();
        _coverArtService = new CoverArtService(_tagService);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testFolder))
        {
            Directory.Delete(_testFolder, true);
        }
    }

    private byte[] CreateTestImage(int width, int height)
    {
        using var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Blue);

        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
    }

    [Fact]
    public void ValidateImageSize_ValidSize_ReturnsTrue()
    {
        var imageData = CreateTestImage(1000, 1000);

        var result = _coverArtService.ValidateImageSize(imageData, out var width, out var height);

        result.Should().BeTrue();
        width.Should().Be(1000);
        height.Should().Be(1000);
    }

    [Fact]
    public void ValidateImageSize_TooSmall_ReturnsFalse()
    {
        var imageData = CreateTestImage(400, 400);

        var result = _coverArtService.ValidateImageSize(imageData, out var width, out var height);

        result.Should().BeFalse();
        width.Should().Be(400);
        height.Should().Be(400);
    }

    [Fact]
    public void ValidateImageSize_AtMinimum_ReturnsTrue()
    {
        var imageData = CreateTestImage(500, 500);

        var result = _coverArtService.ValidateImageSize(imageData, out var width, out var height);

        result.Should().BeTrue();
        width.Should().Be(500);
        height.Should().Be(500);
    }

    [Fact]
    public void ValidateImageSize_CustomMinimum_UsesCustomValue()
    {
        _coverArtService.MinimumDimension = 800;
        var imageData = CreateTestImage(600, 600);

        var result = _coverArtService.ValidateImageSize(imageData, out _, out _);

        result.Should().BeFalse();
    }

    [Fact]
    public void ValidateImageSize_InvalidData_ReturnsFalse()
    {
        var invalidData = new byte[] { 0, 1, 2, 3, 4, 5 };

        var result = _coverArtService.ValidateImageSize(invalidData, out var width, out var height);

        result.Should().BeFalse();
        width.Should().Be(0);
        height.Should().Be(0);
    }

    [Fact]
    public void FindLocalCoverArt_FindsFolderJpg()
    {
        var imageData = CreateTestImage(1000, 1000);
        File.WriteAllBytes(Path.Combine(_testFolder, "folder.jpg"), imageData);

        var result = _coverArtService.FindLocalCoverArt(_testFolder);

        result.Should().NotBeNull();
        result!.Value.mimeType.Should().Be("image/jpeg");
    }

    [Fact]
    public void FindLocalCoverArt_FindsCoverJpg()
    {
        var imageData = CreateTestImage(1000, 1000);
        File.WriteAllBytes(Path.Combine(_testFolder, "cover.jpg"), imageData);

        var result = _coverArtService.FindLocalCoverArt(_testFolder);

        result.Should().NotBeNull();
    }

    [Fact]
    public void FindLocalCoverArt_FindsAlbumJpg()
    {
        var imageData = CreateTestImage(1000, 1000);
        File.WriteAllBytes(Path.Combine(_testFolder, "album.jpg"), imageData);

        var result = _coverArtService.FindLocalCoverArt(_testFolder);

        result.Should().NotBeNull();
    }

    [Fact]
    public void FindLocalCoverArt_FindsFrontPng()
    {
        var imageData = CreateTestPngImage(1000, 1000);
        File.WriteAllBytes(Path.Combine(_testFolder, "front.png"), imageData);

        var result = _coverArtService.FindLocalCoverArt(_testFolder);

        result.Should().NotBeNull();
        result!.Value.mimeType.Should().Be("image/png");
    }

    [Fact]
    public void FindLocalCoverArt_SkipsTooSmallImages()
    {
        var smallImage = CreateTestImage(400, 400);
        File.WriteAllBytes(Path.Combine(_testFolder, "folder.jpg"), smallImage);

        var result = _coverArtService.FindLocalCoverArt(_testFolder);

        result.Should().BeNull();
    }

    [Fact]
    public void FindLocalCoverArt_NoImages_ReturnsNull()
    {
        var result = _coverArtService.FindLocalCoverArt(_testFolder);

        result.Should().BeNull();
    }

    [Fact]
    public void SaveCoverArtFiles_CreatesFolderCoverAlbumJpg()
    {
        var imageData = CreateTestImage(1000, 1000);

        _coverArtService.SaveCoverArtFiles(_testFolder, imageData);

        File.Exists(Path.Combine(_testFolder, "folder.jpg")).Should().BeTrue();
        File.Exists(Path.Combine(_testFolder, "cover.jpg")).Should().BeTrue();
        File.Exists(Path.Combine(_testFolder, "album.jpg")).Should().BeTrue();
    }

    private byte[] CreateTestPngImage(int width, int height)
    {
        using var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Red);

        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }
}
