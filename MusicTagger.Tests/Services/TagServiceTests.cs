using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class TagServiceTests : IDisposable
{
    private readonly string _testFolder;
    private readonly TagService _tagService;

    public TagServiceTests()
    {
        _testFolder = Path.Combine(Path.GetTempPath(), $"MusicTaggerTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testFolder);
        _tagService = new TagService();
    }

    public void Dispose()
    {
        if (Directory.Exists(_testFolder))
        {
            Directory.Delete(_testFolder, true);
        }
    }

    [Theory]
    [InlineData(".mp3", true)]
    [InlineData(".MP3", true)]
    [InlineData(".flac", true)]
    [InlineData(".FLAC", true)]
    [InlineData(".wav", false)]
    [InlineData(".ogg", false)]
    [InlineData(".txt", false)]
    public void IsSupportedFile_ReturnsCorrectResult(string extension, bool expected)
    {
        var filePath = $@"C:\Music\test{extension}";

        var result = _tagService.IsSupportedFile(filePath);

        result.Should().Be(expected);
    }

    [Fact]
    public void GetAudioFiles_ReturnsOnlySupportedFiles()
    {
        // Create test files
        File.WriteAllText(Path.Combine(_testFolder, "track1.mp3"), "");
        File.WriteAllText(Path.Combine(_testFolder, "track2.flac"), "");
        File.WriteAllText(Path.Combine(_testFolder, "readme.txt"), "");
        File.WriteAllText(Path.Combine(_testFolder, "cover.jpg"), "");

        var result = _tagService.GetAudioFiles(_testFolder).ToList();

        result.Should().HaveCount(2);
        result.Should().Contain(f => f.EndsWith(".mp3"));
        result.Should().Contain(f => f.EndsWith(".flac"));
    }

    [Fact]
    public void GetAudioFiles_NonRecursive_DoesNotIncludeSubfolders()
    {
        // Create files in root
        File.WriteAllText(Path.Combine(_testFolder, "track1.mp3"), "");

        // Create subfolder with files
        var subFolder = Path.Combine(_testFolder, "subfolder");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "track2.mp3"), "");

        var result = _tagService.GetAudioFiles(_testFolder, recursive: false).ToList();

        result.Should().HaveCount(1);
        result.Should().Contain(f => f.Contains("track1.mp3"));
    }

    [Fact]
    public void GetAudioFiles_Recursive_IncludesSubfolders()
    {
        // Create files in root
        File.WriteAllText(Path.Combine(_testFolder, "track1.mp3"), "");

        // Create subfolder with files
        var subFolder = Path.Combine(_testFolder, "subfolder");
        Directory.CreateDirectory(subFolder);
        File.WriteAllText(Path.Combine(subFolder, "track2.mp3"), "");

        var result = _tagService.GetAudioFiles(_testFolder, recursive: true).ToList();

        result.Should().HaveCount(2);
    }

    [Fact]
    public void GetAudioFiles_EmptyFolder_ReturnsEmpty()
    {
        var result = _tagService.GetAudioFiles(_testFolder).ToList();

        result.Should().BeEmpty();
    }
}
