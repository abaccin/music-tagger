using System.Text;

namespace MusicTagger.Services;

/// <summary>
/// Generates HTML reports for music processing operations
/// </summary>
public class ReportGenerator
{
    private readonly List<AlbumReport> _albums = [];
    private AlbumReport? _currentAlbum;
    private readonly DateTime _startTime;

    public ReportGenerator()
    {
        _startTime = DateTime.Now;
    }

    /// <summary>
    /// Start tracking a new album
    /// </summary>
    public void StartAlbum(string path, string artist, string album, int? year)
    {
        _currentAlbum = new AlbumReport
        {
            Path = path,
            Artist = artist,
            Album = album,
            Year = year
        };
        _albums.Add(_currentAlbum);
    }

    /// <summary>
    /// Log an operation for the current album
    /// </summary>
    public void LogOperation(string step, string message, OperationStatus status = OperationStatus.Info)
    {
        _currentAlbum?.Operations.Add(new Operation
        {
            Step = step,
            Message = message,
            Status = status,
            Timestamp = DateTime.Now
        });
    }

    /// <summary>
    /// Set the cover art for the current album
    /// </summary>
    public void SetCoverArt(byte[] imageData, string source)
    {
        if (_currentAlbum != null)
        {
            _currentAlbum.CoverArtBase64 = Convert.ToBase64String(imageData);
            _currentAlbum.CoverArtSource = source;
        }
    }

    /// <summary>
    /// Set track list for the current album
    /// </summary>
    public void SetTracks(List<string> tracks)
    {
        if (_currentAlbum != null)
        {
            _currentAlbum.Tracks = tracks;
        }
    }

    /// <summary>
    /// Generate the HTML report and save to file
    /// </summary>
    public string GenerateReport(string outputPath)
    {
        var reportPath = Path.Combine(outputPath, $"MusicTagger_Report_{_startTime:yyyyMMdd_HHmmss}.html");
        var html = GenerateHtml();
        File.WriteAllText(reportPath, html);
        return reportPath;
    }

    private string GenerateHtml()
    {
        var sb = new StringBuilder();
        
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("    <meta charset=\"UTF-8\">");
        sb.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine($"    <title>MusicTagger Report - {_startTime:yyyy-MM-dd HH:mm}</title>");
        sb.AppendLine("    <style>");
        sb.AppendLine(GetCss());
        sb.AppendLine("    </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        
        // Header
        sb.AppendLine("    <header>");
        sb.AppendLine("        <h1>🎵 MusicTagger Report</h1>");
        sb.AppendLine($"        <p class=\"timestamp\">Generated: {_startTime:yyyy-MM-dd HH:mm:ss}</p>");
        sb.AppendLine($"        <p class=\"summary\">Processed {_albums.Count} album(s)</p>");
        sb.AppendLine("    </header>");
        
        // Summary stats
        var totalOps = _albums.Sum(a => a.Operations.Count);
        var successOps = _albums.Sum(a => a.Operations.Count(o => o.Status == OperationStatus.Success));
        var warningOps = _albums.Sum(a => a.Operations.Count(o => o.Status == OperationStatus.Warning));
        var errorOps = _albums.Sum(a => a.Operations.Count(o => o.Status == OperationStatus.Error));
        
        sb.AppendLine("    <div class=\"stats\">");
        sb.AppendLine($"        <div class=\"stat\"><span class=\"number\">{_albums.Count}</span><span class=\"label\">Albums</span></div>");
        sb.AppendLine($"        <div class=\"stat success\"><span class=\"number\">{successOps}</span><span class=\"label\">Success</span></div>");
        sb.AppendLine($"        <div class=\"stat warning\"><span class=\"number\">{warningOps}</span><span class=\"label\">Warnings</span></div>");
        sb.AppendLine($"        <div class=\"stat error\"><span class=\"number\">{errorOps}</span><span class=\"label\">Errors</span></div>");
        sb.AppendLine("    </div>");
        
        // Albums
        sb.AppendLine("    <main>");
        foreach (var album in _albums)
        {
            sb.AppendLine(GenerateAlbumHtml(album));
        }
        sb.AppendLine("    </main>");
        
        sb.AppendLine("    <footer>");
        sb.AppendLine("        <p>MusicTagger - Music File Organization Tool</p>");
        sb.AppendLine("    </footer>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");
        
        return sb.ToString();
    }

    private static string GenerateAlbumHtml(AlbumReport album)
    {
        var sb = new StringBuilder();
        
        var hasErrors = album.Operations.Any(o => o.Status == OperationStatus.Error);
        var hasWarnings = album.Operations.Any(o => o.Status == OperationStatus.Warning);
        var statusClass = hasErrors ? "error" : hasWarnings ? "warning" : "success";
        
        sb.AppendLine($"        <article class=\"album {statusClass}\">");
        sb.AppendLine("            <div class=\"album-header\">");
        
        // Cover art
        if (!string.IsNullOrEmpty(album.CoverArtBase64))
        {
            sb.AppendLine($"                <img class=\"cover\" src=\"data:image/jpeg;base64,{album.CoverArtBase64}\" alt=\"Album Cover\">");
        }
        else
        {
            sb.AppendLine("                <div class=\"cover placeholder\">No Cover</div>");
        }
        
        // Album info
        sb.AppendLine("                <div class=\"album-info\">");
        sb.AppendLine($"                    <h2>{EscapeHtml(album.Album)}</h2>");
        sb.AppendLine($"                    <p class=\"artist\">{EscapeHtml(album.Artist)}</p>");
        if (album.Year.HasValue)
        {
            sb.AppendLine($"                    <p class=\"year\">{album.Year}</p>");
        }
        if (!string.IsNullOrEmpty(album.CoverArtSource))
        {
            sb.AppendLine($"                    <p class=\"art-source\">Art: {EscapeHtml(album.CoverArtSource)}</p>");
        }
        sb.AppendLine($"                    <p class=\"path\" title=\"{EscapeHtml(album.Path)}\">{EscapeHtml(ShortenPath(album.Path))}</p>");
        sb.AppendLine("                </div>");
        sb.AppendLine("            </div>");
        
        // Operations log
        sb.AppendLine("            <details class=\"operations\">");
        sb.AppendLine($"                <summary>Operations ({album.Operations.Count})</summary>");
        sb.AppendLine("                <table>");
        sb.AppendLine("                    <thead><tr><th>Step</th><th>Status</th><th>Message</th></tr></thead>");
        sb.AppendLine("                    <tbody>");
        foreach (var op in album.Operations)
        {
            var statusIcon = op.Status switch
            {
                OperationStatus.Success => "✓",
                OperationStatus.Warning => "⚠",
                OperationStatus.Error => "✗",
                _ => "ℹ"
            };
            sb.AppendLine($"                        <tr class=\"{op.Status.ToString().ToLower()}\">");
            sb.AppendLine($"                            <td>{EscapeHtml(op.Step)}</td>");
            sb.AppendLine($"                            <td class=\"status\">{statusIcon}</td>");
            sb.AppendLine($"                            <td>{EscapeHtml(op.Message)}</td>");
            sb.AppendLine("                        </tr>");
        }
        sb.AppendLine("                    </tbody>");
        sb.AppendLine("                </table>");
        sb.AppendLine("            </details>");
        
        // Track list
        if (album.Tracks.Count > 0)
        {
            sb.AppendLine("            <details class=\"tracks\">");
            sb.AppendLine($"                <summary>Tracks ({album.Tracks.Count})</summary>");
            sb.AppendLine("                <ol>");
            foreach (var track in album.Tracks)
            {
                sb.AppendLine($"                    <li>{EscapeHtml(track)}</li>");
            }
            sb.AppendLine("                </ol>");
            sb.AppendLine("            </details>");
        }
        
        sb.AppendLine("        </article>");
        
        return sb.ToString();
    }

    private static string GetCss()
    {
        return @"
        * { box-sizing: border-box; margin: 0; padding: 0; }
        body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #1a1a2e; color: #eee; line-height: 1.6; padding: 20px; }
        header { text-align: center; margin-bottom: 30px; padding: 20px; background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); border-radius: 12px; }
        header h1 { font-size: 2.5em; margin-bottom: 10px; }
        .timestamp { opacity: 0.8; }
        .summary { font-size: 1.2em; margin-top: 10px; }
        .stats { display: flex; justify-content: center; gap: 20px; margin-bottom: 30px; flex-wrap: wrap; }
        .stat { background: #16213e; padding: 20px 30px; border-radius: 10px; text-align: center; min-width: 120px; }
        .stat .number { display: block; font-size: 2em; font-weight: bold; }
        .stat .label { opacity: 0.7; text-transform: uppercase; font-size: 0.8em; }
        .stat.success .number { color: #00d26a; }
        .stat.warning .number { color: #f9ca24; }
        .stat.error .number { color: #ff6b6b; }
        main { max-width: 1200px; margin: 0 auto; }
        .album { background: #16213e; border-radius: 12px; margin-bottom: 20px; overflow: hidden; border-left: 4px solid #667eea; }
        .album.success { border-left-color: #00d26a; }
        .album.warning { border-left-color: #f9ca24; }
        .album.error { border-left-color: #ff6b6b; }
        .album-header { display: flex; gap: 20px; padding: 20px; align-items: flex-start; }
        .cover { width: 150px; height: 150px; object-fit: cover; border-radius: 8px; flex-shrink: 0; }
        .cover.placeholder { background: #0f3460; display: flex; align-items: center; justify-content: center; color: #666; font-size: 0.9em; }
        .album-info { flex: 1; }
        .album-info h2 { font-size: 1.5em; margin-bottom: 5px; color: #fff; }
        .album-info .artist { font-size: 1.1em; color: #a0a0a0; }
        .album-info .year { color: #667eea; font-weight: bold; }
        .album-info .art-source { color: #888; font-size: 0.85em; margin-top: 5px; }
        .album-info .path { color: #666; font-size: 0.8em; margin-top: 10px; word-break: break-all; }
        details { padding: 15px 20px; border-top: 1px solid #0f3460; }
        summary { cursor: pointer; font-weight: bold; color: #667eea; padding: 5px 0; }
        summary:hover { color: #8b9ff9; }
        table { width: 100%; margin-top: 10px; border-collapse: collapse; font-size: 0.9em; }
        th, td { padding: 8px 12px; text-align: left; border-bottom: 1px solid #0f3460; }
        th { color: #888; text-transform: uppercase; font-size: 0.8em; }
        tr.success .status { color: #00d26a; }
        tr.warning .status { color: #f9ca24; }
        tr.error .status { color: #ff6b6b; }
        tr.info .status { color: #667eea; }
        .tracks ol { margin-top: 10px; padding-left: 25px; }
        .tracks li { padding: 3px 0; color: #ccc; }
        footer { text-align: center; padding: 30px; color: #666; font-size: 0.9em; }
        @media (max-width: 600px) {
            .album-header { flex-direction: column; align-items: center; text-align: center; }
            .stats { flex-direction: column; align-items: center; }
        }";
    }

    private static string EscapeHtml(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }

    private static string ShortenPath(string path)
    {
        if (path.Length <= 60) return path;
        var parts = path.Split(Path.DirectorySeparatorChar);
        if (parts.Length <= 3) return path;
        return $"{parts[0]}\\...\\{parts[^2]}\\{parts[^1]}";
    }
}

public class AlbumReport
{
    public string Path { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Album { get; set; } = "";
    public int? Year { get; set; }
    public string? CoverArtBase64 { get; set; }
    public string? CoverArtSource { get; set; }
    public List<string> Tracks { get; set; } = [];
    public List<Operation> Operations { get; set; } = [];
}

public class Operation
{
    public string Step { get; set; } = "";
    public string Message { get; set; } = "";
    public OperationStatus Status { get; set; }
    public DateTime Timestamp { get; set; }
}

public enum OperationStatus
{
    Info,
    Success,
    Warning,
    Error
}
