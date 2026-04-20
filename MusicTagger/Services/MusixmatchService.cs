using System.Text.Json;

namespace MusicTagger.Services;

/// <summary>
/// Service for fetching lyrics from Musixmatch API
/// Free tier: 2000 calls/day, returns 30% of lyrics
/// Full lyrics require commercial license
/// </summary>
public class MusixmatchService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;
    private DateTime _lastRequestTime = DateTime.MinValue;
    private readonly TimeSpan _rateLimitDelay = TimeSpan.FromMilliseconds(500);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string BaseUrl = "https://api.musixmatch.com/ws/1.1";

    public MusixmatchService(string? apiKey = null)
    {
        _apiKey = apiKey ?? MusixmatchClientConfig.ApiKey;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "MusicTagger/1.0.0");
    }

    public bool IsConfigured => !string.IsNullOrEmpty(_apiKey);

    private async Task RateLimitAsync()
    {
        var timeSinceLastRequest = DateTime.UtcNow - _lastRequestTime;
        if (timeSinceLastRequest < _rateLimitDelay)
        {
            await Task.Delay(_rateLimitDelay - timeSinceLastRequest);
        }
        _lastRequestTime = DateTime.UtcNow;
    }

    /// <summary>
    /// Search and get lyrics in one call using the matcher API
    /// </summary>
    public async Task<string?> GetLyricsAsync(string artist, string title)
    {
        if (!IsConfigured)
        {
            return null;
        }

        await RateLimitAsync();

        try
        {
            var url = $"{BaseUrl}/matcher.lyrics.get?apikey={_apiKey}&q_track={Uri.EscapeDataString(title)}&q_artist={Uri.EscapeDataString(artist)}";
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<MusixmatchResponse>(json, JsonOptions);
            
            if (result?.Message?.Header?.StatusCode != 200)
            {
                return null;
            }

            var lyricsBody = result.Message?.Body?.Lyrics?.LyricsBody;
            
            // Musixmatch free tier returns partial lyrics with a notice
            // Remove the notice if present
            if (!string.IsNullOrEmpty(lyricsBody))
            {
                var noticeIndex = lyricsBody.IndexOf("******* This Lyrics is NOT for Commercial use *******", StringComparison.OrdinalIgnoreCase);
                if (noticeIndex > 0)
                {
                    lyricsBody = lyricsBody[..noticeIndex].Trim();
                }
            }

            return string.IsNullOrWhiteSpace(lyricsBody) ? null : lyricsBody;
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Musixmatch error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Search for tracks
    /// </summary>
    public async Task<List<MusixmatchTrack>> SearchTracksAsync(string query, int limit = 5)
    {
        if (!IsConfigured)
        {
            return [];
        }

        await RateLimitAsync();

        try
        {
            var url = $"{BaseUrl}/track.search?apikey={_apiKey}&q={Uri.EscapeDataString(query)}&page_size={limit}&s_track_rating=desc";
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<MusixmatchSearchResponse>(json, JsonOptions);
            
            if (result?.Message?.Header?.StatusCode != 200)
            {
                return [];
            }

            return result.Message?.Body?.TrackList?.Select(t => t.Track).Where(t => t != null).ToList()! ?? [];
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Musixmatch search error: {ex.Message}");
            return [];
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }

    // Response models
    public class MusixmatchResponse
    {
        public MusixmatchMessage? Message { get; set; }
    }

    public class MusixmatchSearchResponse
    {
        public MusixmatchSearchMessage? Message { get; set; }
    }

    public class MusixmatchMessage
    {
        public MusixmatchHeader? Header { get; set; }
        public MusixmatchBody? Body { get; set; }
    }

    public class MusixmatchSearchMessage
    {
        public MusixmatchHeader? Header { get; set; }
        public MusixmatchSearchBody? Body { get; set; }
    }

    public class MusixmatchHeader
    {
        public int StatusCode { get; set; }
    }

    public class MusixmatchBody
    {
        public MusixmatchLyrics? Lyrics { get; set; }
    }

    public class MusixmatchSearchBody
    {
        public List<MusixmatchTrackWrapper>? TrackList { get; set; }
    }

    public class MusixmatchTrackWrapper
    {
        public MusixmatchTrack? Track { get; set; }
    }

    public class MusixmatchLyrics
    {
        public int LyricsId { get; set; }
        public string? LyricsBody { get; set; }
        public int Instrumental { get; set; }
        public string? LyricsCopyright { get; set; }
    }

    public class MusixmatchTrack
    {
        public int TrackId { get; set; }
        public string? TrackName { get; set; }
        public string? ArtistName { get; set; }
        public string? AlbumName { get; set; }
        public int HasLyrics { get; set; }
    }
}
