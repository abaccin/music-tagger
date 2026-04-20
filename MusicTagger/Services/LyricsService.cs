namespace MusicTagger.Services;

/// <summary>
/// Orchestrator service that combines multiple lyrics providers
/// Tries LRCLIB first (free, full lyrics), falls back to Musixmatch
/// </summary>
public class LyricsService : IDisposable
{
    private readonly LrclibService _lrclibService;
    private readonly MusixmatchService _musixmatchService;

    public LyricsService()
    {
        _lrclibService = new LrclibService();
        _musixmatchService = new MusixmatchService();
    }

    /// <summary>
    /// Fetch lyrics from available providers
    /// Returns null if no lyrics found from any provider
    /// </summary>
    public async Task<LyricsResult?> FetchLyricsAsync(string artist, string title, string? album = null, int? durationSeconds = null)
    {
        // Try LRCLIB first (free, full lyrics)
        var lrclibResult = await _lrclibService.GetLyricsAsync(artist, title, album, durationSeconds);
        
        if (lrclibResult != null)
        {
            if (lrclibResult.Instrumental)
            {
                return new LyricsResult
                {
                    Source = "LRCLIB",
                    IsInstrumental = true,
                    Lyrics = null
                };
            }

            if (!string.IsNullOrWhiteSpace(lrclibResult.PlainLyrics))
            {
                return new LyricsResult
                {
                    Source = "LRCLIB",
                    IsInstrumental = false,
                    Lyrics = lrclibResult.PlainLyrics,
                    SyncedLyrics = lrclibResult.SyncedLyrics
                };
            }
        }

        // Fall back to Musixmatch
        if (_musixmatchService.IsConfigured)
        {
            var musixmatchLyrics = await _musixmatchService.GetLyricsAsync(artist, title);
            
            if (!string.IsNullOrWhiteSpace(musixmatchLyrics))
            {
                return new LyricsResult
                {
                    Source = "Musixmatch",
                    IsInstrumental = false,
                    Lyrics = musixmatchLyrics
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Check which providers are available
    /// </summary>
    public ProviderStatus GetProviderStatus()
    {
        return new ProviderStatus
        {
            LrclibAvailable = true, // Always available, no API key needed
            MusixmatchAvailable = _musixmatchService.IsConfigured
        };
    }

    public void Dispose()
    {
        _lrclibService.Dispose();
        _musixmatchService.Dispose();
        GC.SuppressFinalize(this);
    }

    public class LyricsResult
    {
        public required string Source { get; set; }
        public bool IsInstrumental { get; set; }
        public string? Lyrics { get; set; }
        public string? SyncedLyrics { get; set; }
    }

    public class ProviderStatus
    {
        public bool LrclibAvailable { get; set; }
        public bool MusixmatchAvailable { get; set; }
    }
}
