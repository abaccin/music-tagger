using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class CleanupServiceTests : IDisposable
{
    private readonly string _testFolder;
    private readonly CleanupService _cleanupService;

    public CleanupServiceTests()
    {
        _testFolder = Path.Combine(Path.GetTempPath(), $"MusicTaggerTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testFolder);
        _cleanupService = new CleanupService();
    }

    public void Dispose()
    {
        if (Directory.Exists(_testFolder))
        {
            Directory.Delete(_testFolder, true);
        }
    }

    [Fact]
    public void CountJunk_DetectsJunkFiles()
    {
        // Create junk files
        File.WriteAllText(Path.Combine(_testFolder, "desktop.ini"), "");
        File.WriteAllText(Path.Combine(_testFolder, "Thumbs.db"), "");
        File.WriteAllText(Path.Combine(_testFolder, "playlist.m3u"), "");
        File.WriteAllText(Path.Combine(_testFolder, "debug.log"), "");

        // Create non-junk files
        File.WriteAllText(Path.Combine(_testFolder, "track.mp3"), "");

        var (fileCount, folderCount) = _cleanupService.CountJunk(_testFolder);

        fileCount.Should().Be(4);
        folderCount.Should().Be(0);
    }

    [Fact]
    public void CountJunk_DetectsJunkFolders()
    {
        Directory.CreateDirectory(Path.Combine(_testFolder, ".Thumbnails"));
        Directory.CreateDirectory(Path.Combine(_testFolder, "@eaDir"));
        Directory.CreateDirectory(Path.Combine(_testFolder, "__MACOSX"));

        var (fileCount, folderCount) = _cleanupService.CountJunk(_testFolder);

        fileCount.Should().Be(0);
        folderCount.Should().Be(3);
    }

    [Fact]
    public void CountJunk_Recursive_IncludesSubfolders()
    {
        // Create subfolder with junk
        var subFolder = Path.Combine(_testFolder, "Album");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "desktop.ini"), "");

        var (fileCount, _) = _cleanupService.CountJunk(_testFolder, recursive: true);

        fileCount.Should().Be(1);
    }

    [Fact]
    public void CountJunk_NonRecursive_ExcludesSubfolders()
    {
        // Create subfolder with junk
        var subFolder = Path.Combine(_testFolder, "Album");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "desktop.ini"), "");

        var (fileCount, _) = _cleanupService.CountJunk(_testFolder, recursive: false);

        fileCount.Should().Be(0);
    }

    [Fact]
    public void CleanupFolder_RemovesJunkFiles()
    {
        var junkFile = Path.Combine(_testFolder, "Thumbs.db");
        var keepFile = Path.Combine(_testFolder, "track.mp3");
        File.WriteAllText(junkFile, "");
        File.WriteAllText(keepFile, "");

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        File.Exists(junkFile).Should().BeFalse();
        File.Exists(keepFile).Should().BeTrue();
    }

    [Fact]
    public void CleanupFolder_RemovesJunkFolders()
    {
        var junkFolder = Path.Combine(_testFolder, ".Thumbnails");
        var keepFolder = Path.Combine(_testFolder, "CD1");
        Directory.CreateDirectory(junkFolder);
        Directory.CreateDirectory(keepFolder);

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        Directory.Exists(junkFolder).Should().BeFalse();
        Directory.Exists(keepFolder).Should().BeTrue();
    }

    [Fact]
    public void CleanupFolder_DryRun_DoesNotDelete()
    {
        var junkFile = Path.Combine(_testFolder, "Thumbs.db");
        File.WriteAllText(junkFile, "");

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: true);

        File.Exists(junkFile).Should().BeTrue();
    }

    [Theory]
    [InlineData("desktop.ini")]
    [InlineData("Thumbs.db")]
    [InlineData(".DS_Store")]
    [InlineData("playlist.m3u")]
    [InlineData("playlist.m3u8")]
    [InlineData("playlist.pls")]
    [InlineData("album.cue")]
    [InlineData("info.nfo")]
    [InlineData("readme.txt")]
    [InlineData("link.url")]
    [InlineData("checksum.sfv")]
    [InlineData("debug.log")]
    public void CleanupFolder_RemovesSpecificJunkFile(string fileName)
    {
        var filePath = Path.Combine(_testFolder, fileName);
        File.WriteAllText(filePath, "test content");

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        File.Exists(filePath).Should().BeFalse($"'{fileName}' should be removed as junk");
    }

    [Theory]
    [InlineData(".Thumbnails")]
    [InlineData(".thumbnails")]
    [InlineData("@eaDir")]
    [InlineData(".AppleDouble")]
    [InlineData("__MACOSX")]
    public void CleanupFolder_RemovesSpecificJunkFolder(string folderName)
    {
        var folderPath = Path.Combine(_testFolder, folderName);
        Directory.CreateDirectory(folderPath);

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        Directory.Exists(folderPath).Should().BeFalse($"'{folderName}' should be removed as junk");
    }

    [Theory]
    [InlineData("e091788for2[1].jpg")]
    [InlineData("cover[2].png")]
    [InlineData("image[10].jpeg")]
    public void CleanupFolder_RemovesBrowserDownloadConflictFiles(string fileName)
    {
        var filePath = Path.Combine(_testFolder, fileName);
        File.WriteAllText(filePath, "test content");

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        File.Exists(filePath).Should().BeFalse($"'{fileName}' should be removed as a browser download conflict file");
    }

    [Fact]
    public void CountJunk_DetectsBrowserDownloadConflictFiles()
    {
        File.WriteAllText(Path.Combine(_testFolder, "e091788for2[1].jpg"), "");
        File.WriteAllText(Path.Combine(_testFolder, "track.mp3"), "");

        var (fileCount, _) = _cleanupService.CountJunk(_testFolder);

        fileCount.Should().BeGreaterThanOrEqualTo(1);
    }

    [Theory]
    [InlineData("folder.jpg")]
    [InlineData("Folder.jpg")]
    [InlineData("cover.jpg")]
    [InlineData("Cover.jpg")]
    [InlineData("album.jpg")]
    [InlineData("Album.jpg")]
    public void CleanupFolder_KeepsProtectedImageFiles(string fileName)
    {
        var filePath = Path.Combine(_testFolder, fileName);
        File.WriteAllText(filePath, "test content");

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        File.Exists(filePath).Should().BeTrue($"'{fileName}' should be kept as album art");
    }

    [Theory]
    [InlineData("AlbumArt_12345.jpg")]
    [InlineData("AlbumArtSmall.jpg")]
    [InlineData("random.jpg")]
    [InlineData("e091788for2.jpeg")]
    public void CleanupFolder_RemovesNonProtectedImageFiles(string fileName)
    {
        var filePath = Path.Combine(_testFolder, fileName);
        File.WriteAllText(filePath, "test content");

        _cleanupService.CleanupFolder(_testFolder, recursive: false, dryRun: false);

        File.Exists(filePath).Should().BeFalse($"'{fileName}' should be removed as a non-protected image file");
    }
}
