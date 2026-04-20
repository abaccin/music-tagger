using System.Text.Json;
using MusicTagger.Models;

namespace MusicTagger.Services;

/// <summary>
/// Service for searching and retrieving album information from Discogs API
/// </summary>
public class DiscogsService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _authToken;
    private DateTime _lastRequestTime = DateTime.MinValue;
    private readonly TimeSpan _rateLimitDelay = TimeSpan.FromSeconds(1.1); // 60 req/min = ~1 req/sec
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public DiscogsService(string? authToken = null)
    {
        _authToken = authToken ?? DiscogsClientConfig.Default.AuthToken;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "MusicTagger/1.0.0");
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Discogs token={_authToken}");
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
    /// Search for releases matching artist and album
    /// </summary>
    public async Task<List<DiscogsApi.SearchResult>> SearchReleaseAsync(string artist, string album, int limit = 10, int? yearHint = null)
    {
        await RateLimitAsync();

        try
        {
            var url = $"{DiscogsApi.BaseUrl}/database/search?artist={Uri.EscapeDataString(artist)}&release_title={Uri.EscapeDataString(album)}&type=master&per_page={limit}";
            
            if (yearHint.HasValue)
            {
                url += $"&year={yearHint.Value}";
            }

            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return [];

            var json = await response.Content.ReadAsStringAsync();
            var searchResponse = JsonSerializer.Deserialize<DiscogsApi.SearchResponse>(json, JsonOptions);
            
            return searchResponse?.Results ?? [];
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Discogs search error: {ex.Message}");
            return [];
        }
    }

    /// <summary>
    /// Get detailed release information
    /// </summary>
    public async Task<DiscogsApi.Release?> GetReleaseAsync(int releaseId)
    {
        await RateLimitAsync();

        try
        {
            var response = await _httpClient.GetAsync($"{DiscogsApi.BaseUrl}/releases/{releaseId}");
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<DiscogsApi.Release>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Discogs release error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Get master release information
    /// </summary>
    public async Task<DiscogsApi.MasterRelease?> GetMasterReleaseAsync(int masterId)
    {
        await RateLimitAsync();

        try
        {
            var response = await _httpClient.GetAsync($"{DiscogsApi.BaseUrl}/masters/{masterId}");
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<DiscogsApi.MasterRelease>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Discogs master error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Map a Discogs release to our AlbumInfo model
    /// </summary>
    public AlbumInfo MapReleaseToAlbum(DiscogsApi.Release release, string folderPath, int masterYear = 0)
    {
        // Get artist name (join multiple artists)
        var artistName = release.Artists.FirstOrDefault()?.Name ?? "";
        if (release.Artists.Count > 1)
        {
            artistName = string.Join(", ", release.Artists.Select(a => a.Name));
        }

        // Use master year if available (original release year), otherwise release year
        var year = masterYear > 0 ? masterYear : release.Year;

        // Get genre (first one)
        var genre = release.Genres.FirstOrDefault() ?? "";

        return new AlbumInfo
        {
            FolderPath = folderPath,
            Name = release.Title,
            Artist = artistName,
            Year = (uint)year,
            Genre = genre,
            MusicBrainzReleaseId = "",
            Tracks = MapTracks(release, folderPath)
        };
    }

    private List<TrackInfo> MapTracks(DiscogsApi.Release release, string folderPath)
    {
        var tracks = new List<TrackInfo>();
        var trackNumber = 1;

        foreach (var track in release.Tracklist)
        {
            // Skip non-track items (like headers)
            if (string.IsNullOrEmpty(track.Title) || track.Type != "track")
            {
                continue;
            }

            tracks.Add(new TrackInfo
            {
                TrackNumber = (uint)trackNumber++,
                Title = track.Title,
                Album = release.Title,
                AlbumArtist = release.Artists.FirstOrDefault()?.Name ?? "",
                Artist = track.Artists?.FirstOrDefault()?.Name ?? release.Artists.FirstOrDefault()?.Name ?? "",
                Year = (uint)release.Year,
                Genre = release.Genres.FirstOrDefault() ?? ""
            });
        }

        return tracks;
    }

    /// <summary>
    /// Search and get best matching release, trying multiple search strategies
    /// </summary>
    public async Task<(DiscogsApi.Release release, DiscogsApi.MasterRelease? master)?> FindBestMatchAsync(string artist, string album, int? yearHint = null)
    {
        // Strategy 1: Try exact search
        var searchResults = await SearchReleaseAsync(artist, album, yearHint: yearHint);

        // Strategy 2: If no results, try with split compound words
        if (searchResults.Count == 0)
        {
            var splitAlbum = SplitCompoundWords(album);
            if (splitAlbum != album)
            {
                searchResults = await SearchReleaseAsync(artist, splitAlbum, yearHint: yearHint);
            }
        }

        // Strategy 3: If still no results, try broader search with just artist + year
        if (searchResults.Count == 0 && yearHint.HasValue)
        {
            searchResults = await SearchByArtistAndYearAsync(artist, yearHint.Value);
        }

        if (searchResults.Count == 0)
        {
            return null;
        }

        // Find the best match - MUST match both artist AND album (with fuzzy matching)
        DiscogsApi.SearchResult? bestMatch = null;
        foreach (var result in searchResults)
        {
            var resultArtist = ExtractArtistFromTitle(result.Title);
            
            if (IsArtistMatch(artist, resultArtist) && IsAlbumMatchFuzzy(album, result.Title))
            {
                bestMatch = result;
                break;
            }
        }

        if (bestMatch == null)
        {
            return null;
        }

        // Get master release
        DiscogsApi.MasterRelease? master = null;
        DiscogsApi.Release? release = null;

        if (bestMatch.Type == "master" && bestMatch.MasterId > 0)
        {
            master = await GetMasterReleaseAsync(bestMatch.MasterId.Value);
            if (master?.MainReleaseId > 0)
            {
                release = await GetReleaseAsync(master.MainReleaseId);
            }
        }
        else if (bestMatch.Id > 0)
        {
            release = await GetReleaseAsync(bestMatch.Id);
            if (release?.MasterId > 0)
            {
                master = await GetMasterReleaseAsync(release.MasterId);
            }
        }

        if (release == null)
        {
            return null;
        }

        // Final validation: verify the release artist matches
        var releaseArtist = release.Artists.FirstOrDefault()?.Name ?? "";
        if (!IsArtistMatch(artist, releaseArtist))
        {
            ConsoleUI.WriteInfo($"Discogs: Artist mismatch - expected '{artist}', got '{releaseArtist}'");
            return null;
        }

        return (release, master);
    }

    /// <summary>
    /// Search by artist and year only (broader search when title doesn't match)
    /// </summary>
    private async Task<List<DiscogsApi.SearchResult>> SearchByArtistAndYearAsync(string artist, int year)
    {
        await RateLimitAsync();

        try
        {
            var url = $"{DiscogsApi.BaseUrl}/database/search?artist={Uri.EscapeDataString(artist)}&year={year}&type=master&per_page=25";
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return [];

            var json = await response.Content.ReadAsStringAsync();
            var searchResponse = JsonSerializer.Deserialize<DiscogsApi.SearchResponse>(json, JsonOptions);
            
            return searchResponse?.Results ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Split compound words like "Selfportrait" → "Self Portrait"
    /// </summary>
    private static string SplitCompoundWords(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        // Handle known compound words that don't follow camelCase
        var lowerText = text.ToLowerInvariant();
        var compoundPatterns = new Dictionary<string, string>
        {
            { "selfportrait", "Self Portrait" },
            { "darkside", "Dark Side" },
        };

        if (compoundPatterns.TryGetValue(lowerText, out var replacement))
        {
            return replacement;
        }

        // Insert space before uppercase letters (camelCase/PascalCase)
        var result = System.Text.RegularExpressions.Regex.Replace(text, @"(?<!^)(?=[A-Z])", " ");
        
        return result;
    }

    private static string ExtractArtistFromTitle(string? title)
    {
        if (string.IsNullOrEmpty(title)) return "";
        var dashIndex = title.IndexOf(" - ");
        return dashIndex > 0 ? title[..dashIndex].Trim() : "";
    }

    private static bool IsArtistMatch(string expected, string? actual)
    {
        if (string.IsNullOrEmpty(actual)) return false;

        var normalizedExpected = NormalizeForComparison(expected);
        var normalizedActual = NormalizeForComparison(actual);

        if (normalizedExpected == normalizedActual) return true;
        if (normalizedActual.Contains(normalizedExpected) || normalizedExpected.Contains(normalizedActual))
            return true;

        var expectedWords = normalizedExpected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var actualWords = normalizedActual.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (expectedWords.Length == 0) return false;

        var matchingWords = expectedWords.Count(w => actualWords.Contains(w));
        return (double)matchingWords / expectedWords.Length >= 0.5;
    }

    /// <summary>
    /// Fuzzy album matching that handles compound words (e.g., "Selfportrait" matches "Self Portrait")
    /// </summary>
    private static bool IsAlbumMatchFuzzy(string expected, string? actual)
    {
        if (string.IsNullOrEmpty(actual)) return false;

        // Extract album from "Artist - Album" format
        var albumPart = actual;
        var dashIndex = actual.IndexOf(" - ");
        if (dashIndex > 0)
        {
            albumPart = actual[(dashIndex + 3)..].Trim();
        }

        // Normalize both (removes spaces, punctuation, converts to lowercase)
        var normalizedExpected = NormalizeForComparison(expected);
        var normalizedActual = NormalizeForComparison(albumPart);

        // Direct match
        if (normalizedExpected == normalizedActual) return true;

        // Try with compound word split
        var splitExpected = NormalizeForComparison(SplitCompoundWords(expected));
        if (splitExpected == normalizedActual) return true;

        // Word-based matching
        var expectedWords = splitExpected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var actualWords = normalizedActual.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (expectedWords.Length == 0) return false;

        // All expected words must be present
        var matchingWords = expectedWords.Count(w => actualWords.Contains(w));
        if (matchingWords < expectedWords.Length) return false;

        // Reject problematic variants
        var extraWords = actualWords.Except(expectedWords).ToList();
        var problematicTerms = new[] { "outtakes", "live", "tribute", "cover", "remix", "bootleg", "demo", "sessions" };
        if (extraWords.Any(w => problematicTerms.Contains(w)))
            return false;

        return true;
    }

    private static bool IsAlbumMatch(string expected, string? actual)
    {
        if (string.IsNullOrEmpty(actual)) return false;

        var normalizedExpected = NormalizeForComparison(expected);
        var normalizedActual = NormalizeForComparison(actual);

        if (normalizedExpected == normalizedActual) return true;

        var expectedWords = normalizedExpected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var actualWords = normalizedActual.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (expectedWords.Length == 0) return false;

        var matchingWords = expectedWords.Count(w => actualWords.Contains(w));
        if (matchingWords < expectedWords.Length) return false;

        var extraWords = actualWords.Except(expectedWords).ToList();
        var problematicTerms = new[] { "outtakes", "live", "tribute", "cover", "remix", "bootleg", "demo", "sessions" };
        if (extraWords.Any(w => problematicTerms.Contains(w)))
            return false;

        return true;
    }

    private static string NormalizeForComparison(string text)
    {
        var normalized = new string(text
            .ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            .ToArray());

        return string.Join(" ", normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}
