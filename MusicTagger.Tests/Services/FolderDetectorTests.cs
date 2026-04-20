using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class FolderDetectorTests : IDisposable
{
    private readonly string _testFolder;
    private readonly TagService _tagService;
    private readonly FolderDetector _folderDetector;

    public FolderDetectorTests()
    {
        _testFolder = Path.Combine(Path.GetTempPath(), $"MusicTaggerTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testFolder);
        _tagService = new TagService();
        _folderDetector = new FolderDetector(_tagService);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testFolder))
        {
            Directory.Delete(_testFolder, true);
        }
    }

    [Fact]
    public void DetectFolderType_WithAudioFiles_ReturnsAlbum()
    {
        File.WriteAllText(Path.Combine(_testFolder, "track1.mp3"), "");
        File.WriteAllText(Path.Combine(_testFolder, "track2.mp3"), "");

        var result = _folderDetector.DetectFolderType(_testFolder);

        result.Should().Be(FolderType.Album);
    }

    [Fact]
    public void DetectFolderType_WithAlbumSubfolders_ReturnsArtist()
    {
        var album1 = Path.Combine(_testFolder, "Album1");
        var album2 = Path.Combine(_testFolder, "Album2");
        Directory.CreateDirectory(album1);
        Directory.CreateDirectory(album2);
        File.WriteAllText(Path.Combine(album1, "track1.mp3"), "");
        File.WriteAllText(Path.Combine(album2, "track1.mp3"), "");

        var result = _folderDetector.DetectFolderType(_testFolder);

        result.Should().Be(FolderType.Artist);
    }

    [Fact]
    public void DetectFolderType_EmptyFolder_ReturnsUnknown()
    {
        var result = _folderDetector.DetectFolderType(_testFolder);

        result.Should().Be(FolderType.Unknown);
    }

    [Fact]
    public void DetectFolderType_OnlyNonAudioFiles_ReturnsUnknown()
    {
        File.WriteAllText(Path.Combine(_testFolder, "readme.txt"), "");
        File.WriteAllText(Path.Combine(_testFolder, "cover.jpg"), "");

        var result = _folderDetector.DetectFolderType(_testFolder);

        result.Should().Be(FolderType.Unknown);
    }

    [Fact]
    public void GetAlbumFolders_AlbumFolder_ReturnsSelf()
    {
        File.WriteAllText(Path.Combine(_testFolder, "track1.mp3"), "");

        var result = _folderDetector.GetAlbumFolders(_testFolder).ToList();

        result.Should().HaveCount(1);
        result[0].Should().Be(_testFolder);
    }

    [Fact]
    public void GetAlbumFolders_ArtistFolder_ReturnsAllAlbums()
    {
        var album1 = Path.Combine(_testFolder, "Album1");
        var album2 = Path.Combine(_testFolder, "Album2");
        var album3 = Path.Combine(_testFolder, "Album3");
        Directory.CreateDirectory(album1);
        Directory.CreateDirectory(album2);
        Directory.CreateDirectory(album3);
        File.WriteAllText(Path.Combine(album1, "track.mp3"), "");
        File.WriteAllText(Path.Combine(album2, "track.flac"), "");
        File.WriteAllText(Path.Combine(album3, "track.mp3"), "");

        var result = _folderDetector.GetAlbumFolders(_testFolder).ToList();

        result.Should().HaveCount(3);
    }

    [Fact]
    public void GetAlbumFolders_NestedStructure_FindsAlbums()
    {
        // Artist/Category/Album structure
        var category = Path.Combine(_testFolder, "Studio Albums");
        var album = Path.Combine(category, "First Album");
        Directory.CreateDirectory(album);
        File.WriteAllText(Path.Combine(album, "track.mp3"), "");

        var result = _folderDetector.GetAlbumFolders(_testFolder).ToList();

        result.Should().HaveCount(1);
        result[0].Should().Contain("First Album");
    }

    [Fact]
    public void GetAlbumFolders_EmptyFolder_ReturnsEmpty()
    {
        var result = _folderDetector.GetAlbumFolders(_testFolder).ToList();

        result.Should().BeEmpty();
    }

    [Fact]
    public void GetAlbumFolders_SkipsEmptySubfolders()
    {
        var albumWithFiles = Path.Combine(_testFolder, "RealAlbum");
        var emptyFolder = Path.Combine(_testFolder, "EmptyFolder");
        Directory.CreateDirectory(albumWithFiles);
        Directory.CreateDirectory(emptyFolder);
        File.WriteAllText(Path.Combine(albumWithFiles, "track.mp3"), "");

        var result = _folderDetector.GetAlbumFolders(_testFolder).ToList();

        result.Should().HaveCount(1);
        result[0].Should().Contain("RealAlbum");
    }

    [Theory]
    [InlineData("cd1", true)]
    [InlineData("CD1", true)]
    [InlineData("cd2", true)]
    [InlineData("Disc 1", true)]
    [InlineData("Disc 2", true)]
    [InlineData("disc1", true)]
    [InlineData("disc2", true)]
    [InlineData("(Cd 1)", true)]
    [InlineData("(Cd 2)", true)]
    [InlineData("[Disc 1]", true)]
    [InlineData("[Disc 2]", true)]
    [InlineData("Album (Cd 1)", true)]
    [InlineData("Album (Cd 2)", true)]
    [InlineData("Album1", false)]
    [InlineData("cd", false)]
    [InlineData("disc", false)]
    [InlineData("Some Album", false)]
    public void IsDiscFolder_VariousPatterns_ReturnsExpected(string folderName, bool expected)
    {
        var result = FolderDetector.IsDiscFolder(folderName);

        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("cd1", 1)]
    [InlineData("CD2", 2)]
    [InlineData("Disc 3", 3)]
    [InlineData("disc10", 10)]
    [InlineData("(Cd 5)", 5)]
    [InlineData("[Disc 7]", 7)]
    [InlineData("Album (Cd 4)", 4)]
    public void GetDiscNumber_VariousPatterns_ReturnsExpectedNumber(string folderName, int expected)
    {
        var result = FolderDetector.GetDiscNumber(folderName);

        result.Should().Be(expected);
    }

    [Fact]
    public void DetectFolderType_WithDiscFolders_ReturnsMultiDiscAlbum()
    {
        var disc1 = Path.Combine(_testFolder, "cd1");
        var disc2 = Path.Combine(_testFolder, "cd2");
        Directory.CreateDirectory(disc1);
        Directory.CreateDirectory(disc2);
        File.WriteAllText(Path.Combine(disc1, "track1.mp3"), "");
        File.WriteAllText(Path.Combine(disc2, "track1.mp3"), "");

        var result = _folderDetector.DetectFolderType(_testFolder);

        result.Should().Be(FolderType.MultiDiscAlbum);
    }

    [Fact]
    public void DetectFolderType_WithNamedDiscFolders_ReturnsMultiDiscAlbum()
    {
        var disc1 = Path.Combine(_testFolder, "Disc 1");
        var disc2 = Path.Combine(_testFolder, "Disc 2");
        Directory.CreateDirectory(disc1);
        Directory.CreateDirectory(disc2);
        File.WriteAllText(Path.Combine(disc1, "track1.mp3"), "");
        File.WriteAllText(Path.Combine(disc2, "track1.mp3"), "");

        var result = _folderDetector.DetectFolderType(_testFolder);

        result.Should().Be(FolderType.MultiDiscAlbum);
    }

    [Fact]
    public void GetDiscFolders_ReturnsDiscFoldersInOrder()
    {
        var disc2 = Path.Combine(_testFolder, "cd2");
        var disc1 = Path.Combine(_testFolder, "cd1");
        var disc3 = Path.Combine(_testFolder, "cd3");
        Directory.CreateDirectory(disc1);
        Directory.CreateDirectory(disc2);
        Directory.CreateDirectory(disc3);
        File.WriteAllText(Path.Combine(disc1, "track.mp3"), "");
        File.WriteAllText(Path.Combine(disc2, "track.mp3"), "");
        File.WriteAllText(Path.Combine(disc3, "track.mp3"), "");

        var result = _folderDetector.GetDiscFolders(_testFolder);

        result.Should().HaveCount(3);
        result[0].Item2.Should().Be(1);
        result[1].Item2.Should().Be(2);
        result[2].Item2.Should().Be(3);
    }

    [Fact]
    public void GetAlbumFolders_MultiDiscAlbum_ReturnsParentFolder()
    {
        var disc1 = Path.Combine(_testFolder, "cd1");
        var disc2 = Path.Combine(_testFolder, "cd2");
        Directory.CreateDirectory(disc1);
        Directory.CreateDirectory(disc2);
        File.WriteAllText(Path.Combine(disc1, "track.mp3"), "");
        File.WriteAllText(Path.Combine(disc2, "track.mp3"), "");

        var result = _folderDetector.GetAlbumFolders(_testFolder).ToList();

        result.Should().HaveCount(1);
        result[0].Should().Be(_testFolder);
    }
}
