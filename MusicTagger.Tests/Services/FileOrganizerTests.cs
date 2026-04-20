using FluentAssertions;
using MusicTagger.Models;
using MusicTagger.Services;
using Moq;

namespace MusicTagger.Tests.Services;

public class FileOrganizerTests : IDisposable
{
    private readonly string _testFolder;
    private readonly Mock<TagService> _mockTagService;
    private readonly FileOrganizer _fileOrganizer;

    public FileOrganizerTests()
    {
        _testFolder = Path.Combine(Path.GetTempPath(), $"MusicTaggerTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testFolder);

        // Use real TagService for integration-like tests
        var tagService = new TagService();
        _fileOrganizer = new FileOrganizer(tagService);
        _mockTagService = new Mock<TagService>();
    }

    public void Dispose()
    {
        if (Directory.Exists(_testFolder))
        {
            Directory.Delete(_testFolder, true);
        }
    }

    [Fact]
    public void FlattenArtistSubfolders_MovesNestedFoldersUp()
    {
        // Create structure: ArtistFolder/Category/Album
        var categoryFolder = Path.Combine(_testFolder, "Studio Albums");
        var albumFolder = Path.Combine(categoryFolder, "Machine Head");
        Directory.CreateDirectory(albumFolder);
        File.WriteAllText(Path.Combine(albumFolder, "track.mp3"), "");

        _fileOrganizer.FlattenArtistSubfolders(_testFolder, dryRun: false);

        // Album should now be directly under artist folder
        Directory.Exists(Path.Combine(_testFolder, "Machine Head")).Should().BeTrue();
        Directory.Exists(categoryFolder).Should().BeFalse();
    }

    [Fact]
    public void FlattenArtistSubfolders_DryRun_DoesNotMove()
    {
        var categoryFolder = Path.Combine(_testFolder, "Studio Albums");
        var albumFolder = Path.Combine(categoryFolder, "Machine Head");
        Directory.CreateDirectory(albumFolder);

        _fileOrganizer.FlattenArtistSubfolders(_testFolder, dryRun: true);

        Directory.Exists(albumFolder).Should().BeTrue();
        Directory.Exists(Path.Combine(_testFolder, "Machine Head")).Should().BeFalse();
    }

    [Fact]
    public void FlattenArtistSubfolders_SkipsExistingFolders()
    {
        // Create structure with conflict
        var categoryFolder = Path.Combine(_testFolder, "Category");
        var nestedAlbum = Path.Combine(categoryFolder, "Album");
        var existingAlbum = Path.Combine(_testFolder, "Album");
        Directory.CreateDirectory(nestedAlbum);
        Directory.CreateDirectory(existingAlbum);
        File.WriteAllText(Path.Combine(nestedAlbum, "nested.txt"), "nested");
        File.WriteAllText(Path.Combine(existingAlbum, "existing.txt"), "existing");

        _fileOrganizer.FlattenArtistSubfolders(_testFolder, dryRun: false);

        // Both should still exist - nested shouldn't overwrite existing
        Directory.Exists(nestedAlbum).Should().BeTrue();
        File.Exists(Path.Combine(existingAlbum, "existing.txt")).Should().BeTrue();
    }

    [Fact]
    public void NormalizeAlbumStructure_MovesFilesToRoot()
    {
        // Create nested structure
        var subFolder = Path.Combine(_testFolder, "CD1");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "track.mp3"), "");

        var tagService = new TagService();
        var fileOrganizer = new FileOrganizer(tagService);
        fileOrganizer.NormalizeAlbumStructure(_testFolder, dryRun: false);

        File.Exists(Path.Combine(_testFolder, "track.mp3")).Should().BeTrue();
        Directory.Exists(subFolder).Should().BeFalse();
    }

    [Fact]
    public void NormalizeAlbumStructure_DryRun_DoesNotMove()
    {
        var subFolder = Path.Combine(_testFolder, "CD1");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "track.mp3"), "");

        var tagService = new TagService();
        var fileOrganizer = new FileOrganizer(tagService);
        fileOrganizer.NormalizeAlbumStructure(_testFolder, dryRun: true);

        File.Exists(Path.Combine(subFolder, "track.mp3")).Should().BeTrue();
        File.Exists(Path.Combine(_testFolder, "track.mp3")).Should().BeFalse();
    }

    [Fact]
    public void NormalizeAlbumStructure_SkipsExistingFiles()
    {
        var subFolder = Path.Combine(_testFolder, "CD1");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "track.mp3"), "nested");
        File.WriteAllText(Path.Combine(_testFolder, "track.mp3"), "root");

        var tagService = new TagService();
        var fileOrganizer = new FileOrganizer(tagService);
        fileOrganizer.NormalizeAlbumStructure(_testFolder, dryRun: false);

        // Root file should be unchanged
        File.ReadAllText(Path.Combine(_testFolder, "track.mp3")).Should().Be("root");
        // Nested file should still exist
        File.Exists(Path.Combine(subFolder, "track.mp3")).Should().BeTrue();
    }

    [Fact]
    public void RenameDiscFolders_RenamesCd1ToDisc1()
    {
        var cd1 = Path.Combine(_testFolder, "cd1");
        var cd2 = Path.Combine(_testFolder, "cd2");
        Directory.CreateDirectory(cd1);
        Directory.CreateDirectory(cd2);

        var discFolders = new List<(string, int)> { (cd1, 1), (cd2, 2) };
        var result = _fileOrganizer.RenameDiscFolders(_testFolder, discFolders, dryRun: false);

        result.Should().HaveCount(2);
        Directory.Exists(Path.Combine(_testFolder, "Disc 1")).Should().BeTrue();
        Directory.Exists(Path.Combine(_testFolder, "Disc 2")).Should().BeTrue();
        Directory.Exists(cd1).Should().BeFalse();
        Directory.Exists(cd2).Should().BeFalse();
    }

    [Fact]
    public void RenameDiscFolders_DryRun_DoesNotRename()
    {
        var cd1 = Path.Combine(_testFolder, "cd1");
        Directory.CreateDirectory(cd1);

        var discFolders = new List<(string, int)> { (cd1, 1) };
        var result = _fileOrganizer.RenameDiscFolders(_testFolder, discFolders, dryRun: true);

        result.Should().HaveCount(1);
        result[0].Should().Be(cd1); // Returns original path in dry run
        Directory.Exists(cd1).Should().BeTrue();
        Directory.Exists(Path.Combine(_testFolder, "Disc 1")).Should().BeFalse();
    }

    [Fact]
    public void RenameDiscFolders_AlreadyCorrectName_NoChange()
    {
        var disc1 = Path.Combine(_testFolder, "Disc 1");
        Directory.CreateDirectory(disc1);

        var discFolders = new List<(string, int)> { (disc1, 1) };
        var result = _fileOrganizer.RenameDiscFolders(_testFolder, discFolders, dryRun: false);

        result.Should().HaveCount(1);
        result[0].Should().Be(disc1);
        Directory.Exists(disc1).Should().BeTrue();
    }

    [Fact]
    public void RenameDiscFolders_TargetExists_SkipsRename()
    {
        var cd1 = Path.Combine(_testFolder, "cd1");
        var disc1 = Path.Combine(_testFolder, "Disc 1");
        Directory.CreateDirectory(cd1);
        Directory.CreateDirectory(disc1);
        File.WriteAllText(Path.Combine(cd1, "track.mp3"), "");
        File.WriteAllText(Path.Combine(disc1, "existing.mp3"), "");

        var discFolders = new List<(string, int)> { (cd1, 1) };
        var result = _fileOrganizer.RenameDiscFolders(_testFolder, discFolders, dryRun: false);

        result.Should().HaveCount(1);
        result[0].Should().Be(cd1); // Returns original because target exists
        Directory.Exists(cd1).Should().BeTrue();
        Directory.Exists(disc1).Should().BeTrue();
    }
}
