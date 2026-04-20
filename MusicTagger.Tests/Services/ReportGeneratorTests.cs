using FluentAssertions;
using MusicTagger.Services;

namespace MusicTagger.Tests.Services;

public class ReportGeneratorTests
{
    [Fact]
    public void StartAlbum_AddsAlbumToReport()
    {
        var report = new ReportGenerator();
        
        report.StartAlbum(@"C:\Music\Artist\Album", "Artist Name", "Album Name", 2023);
        
        // Generate report should not throw and should contain the album
        var tempPath = Path.GetTempPath();
        var reportPath = report.GenerateReport(tempPath);
        
        File.Exists(reportPath).Should().BeTrue();
        var content = File.ReadAllText(reportPath);
        content.Should().Contain("Artist Name");
        content.Should().Contain("Album Name");
        content.Should().Contain("2023");
        
        File.Delete(reportPath);
    }

    [Fact]
    public void LogOperation_AddsOperationToCurrentAlbum()
    {
        var report = new ReportGenerator();
        report.StartAlbum(@"C:\Music\Artist\Album", "Artist", "Album", 2023);
        
        report.LogOperation("Test Step", "Test message", OperationStatus.Success);
        
        var tempPath = Path.GetTempPath();
        var reportPath = report.GenerateReport(tempPath);
        
        var content = File.ReadAllText(reportPath);
        content.Should().Contain("Test Step");
        content.Should().Contain("Test message");
        
        File.Delete(reportPath);
    }

    [Fact]
    public void SetTracks_AddsTrackListToReport()
    {
        var report = new ReportGenerator();
        report.StartAlbum(@"C:\Music\Artist\Album", "Artist", "Album", 2023);
        
        report.SetTracks(["01 Track One.mp3", "02 Track Two.mp3"]);
        
        var tempPath = Path.GetTempPath();
        var reportPath = report.GenerateReport(tempPath);
        
        var content = File.ReadAllText(reportPath);
        content.Should().Contain("Track One");
        content.Should().Contain("Track Two");
        
        File.Delete(reportPath);
    }

    [Fact]
    public void GenerateReport_CreatesValidHtmlFile()
    {
        var report = new ReportGenerator();
        report.StartAlbum(@"C:\Music\Artist\Album", "Artist", "Album", 2023);
        report.LogOperation("Cleanup", "Done", OperationStatus.Success);
        report.LogOperation("Tag", "Tagged 10 tracks", OperationStatus.Success);
        
        var tempPath = Path.GetTempPath();
        var reportPath = report.GenerateReport(tempPath);
        
        File.Exists(reportPath).Should().BeTrue();
        var content = File.ReadAllText(reportPath);
        
        // Should be valid HTML
        content.Should().StartWith("<!DOCTYPE html>");
        content.Should().Contain("<html");
        content.Should().Contain("</html>");
        content.Should().Contain("MusicTagger Report");
        
        File.Delete(reportPath);
    }

    [Fact]
    public void GenerateReport_WithMultipleAlbums_IncludesAllAlbums()
    {
        var report = new ReportGenerator();
        
        report.StartAlbum(@"C:\Music\Artist\Album1", "Artist 1", "Album 1", 2020);
        report.LogOperation("Tag", "Done", OperationStatus.Success);
        
        report.StartAlbum(@"C:\Music\Artist\Album2", "Artist 2", "Album 2", 2021);
        report.LogOperation("Tag", "Failed", OperationStatus.Error);
        
        var tempPath = Path.GetTempPath();
        var reportPath = report.GenerateReport(tempPath);
        
        var content = File.ReadAllText(reportPath);
        content.Should().Contain("Album 1");
        content.Should().Contain("Album 2");
        content.Should().Contain("Artist 1");
        content.Should().Contain("Artist 2");
        
        File.Delete(reportPath);
    }
}
