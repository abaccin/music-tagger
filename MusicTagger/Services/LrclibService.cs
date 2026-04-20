using System.Text.Json;

namespace MusicTagger.Services;

/// <summary>
/// Service for fetching lyrics from LRCLIB (https://lrclib.net)
/// Free API, no authentication required
/// </summary>
public class LrclibService : IDisposable
{
    private readonly HttpClient _httpClient;
    private DateTime _lastRequestTime = DateTime.MinValue;
    private readonly TimeSpan _rateLimitDelay = TimeSpan.FromMilliseconds(500);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private const string BaseUrl = "https://lrclib.net/api";

    public LrclibService()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "MusicTagger/1.0.0 (https://github.com/musictagger)");
    }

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
    /// Fetch lyrics for a track by artist and title
    /// </summary>
    public async Task<LrclibResponse?> GetLyricsAsync(string artist, string title, string? album = null, int? duration = null)
    {
        await RateLimitAsync();

        try
        {
            var url = $"{BaseUrl}/get?artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(title)}";
            
            if (!string.IsNullOrEmpty(album))
            {
                url += $"&album_name={Uri.EscapeDataString(album)}";
            }
            
            if (duration.HasValue)
            {
                url += $"&duration={duration.Value}";
            }

            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<LrclibResponse>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"LRCLIB error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Search for lyrics (returns multiple results)
    /// </summary>
    public async Task<List<LrclibSearchResult>> SearchLyricsAsync(string query)
    {
        await RateLimitAsync();

        try
        {
            var url = $"{BaseUrl}/search?q={Uri.EscapeDataString(query)}";
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<List<LrclibSearchResult>>(json, JsonOptions) ?? [];
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"LRCLIB search error: {ex.Message}");
            return [];
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }

    public class LrclibResponse
    {
        public int Id { get; set; }
        public string? TrackName { get; set; }
        public string? ArtistName { get; set; }
        public string? AlbumName { get; set; }
        public double Duration { get; set; }
        public bool Instrumental { get; set; }
        public string? PlainLyrics { get; set; }
        public string? SyncedLyrics { get; set; }
    }

    public class LrclibSearchResult
    {
        public int Id { get; set; }
        public string? TrackName { get; set; }
        public string? ArtistName { get; set; }
        public string? AlbumName { get; set; }
        public double Duration { get; set; }
        public bool Instrumental { get; set; }
    }
}
