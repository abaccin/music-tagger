using System.Drawing;
using System.Text.Json;

namespace MusicTagger.Services;

/// <summary>
/// Service for downloading album art from Discogs API
/// </summary>
public class DiscogsArtService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _authToken;
    private DateTime _lastRequestTime = DateTime.MinValue;
    private readonly TimeSpan _rateLimitDelay = TimeSpan.FromSeconds(1.1);
    private const int MinSize = 500;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public DiscogsArtService(string? authToken = null)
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
    /// Search for album and download cover art
    /// </summary>
    public async Task<(byte[] data, string mimeType, int width, int height)?> SearchAndDownloadAsync(
        string artist, string album, int minSize = MinSize, int? yearHint = null)
    {
        try
        {
            // Strategy 1: Try exact search
            var searchResults = await SearchReleasesAsync(artist, album, yearHint);

            // Strategy 2: If no results, try with split compound words
            if (searchResults.Count == 0)
            {
                var splitAlbum = SplitCompoundWords(album);
                if (splitAlbum != album)
                {
                    searchResults = await SearchReleasesAsync(artist, splitAlbum, yearHint);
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

            // Try each result until we find good artwork
            foreach (var result in searchResults)
            {
                // Validate BOTH artist AND album match (with fuzzy matching)
                var resultArtist = ExtractArtistFromTitle(result.Title);
                if (!IsArtistMatch(artist, resultArtist) || !IsAlbumMatchFuzzy(album, result.Title))
                {
                    continue;
                }

                // Get release or master to get images
                DiscogsApi.Release? release = null;
                if (result.Type == "master" && result.MasterId > 0)
                {
                    var master = await GetMasterReleaseAsync(result.MasterId.Value);
                    if (master?.Images.Count > 0)
                    {
                        // Use master images directly
                        var image = SelectBestImage(master.Images, minSize);
                        if (image != null)
                        {
                            var imageResult = await DownloadImageAsync(image);
                            if (imageResult != null) return imageResult;
                        }
                    }
                    // Fall back to main release
                    if (master?.MainReleaseId > 0)
                    {
                        release = await GetReleaseAsync(master.MainReleaseId);
                    }
                }
                else if (result.Id > 0)
                {
                    release = await GetReleaseAsync(result.Id);
                }

                if (release?.Images.Count > 0)
                {
                    // Final artist validation
                    var releaseArtist = release.Artists.FirstOrDefault()?.Name ?? "";
                    if (!IsArtistMatch(artist, releaseArtist))
                    {
                        continue;
                    }

                    var image = SelectBestImage(release.Images, minSize);
                    if (image != null)
                    {
                        var imageResult = await DownloadImageAsync(image);
                        if (imageResult != null) return imageResult;
                    }
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Discogs art error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Download cover art for a specific release ID
    /// </summary>
    public async Task<(byte[] data, string mimeType, int width, int height)?> DownloadByReleaseIdAsync(
        int releaseId, int minSize = MinSize)
    {
        try
        {
            var release = await GetReleaseAsync(releaseId);
            if (release?.Images == null || release.Images.Count == 0)
            {
                return null;
            }

            var image = SelectBestImage(release.Images, minSize);
            if (image == null)
            {
                return null;
            }

            return await DownloadImageAsync(image);
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Discogs art error: {ex.Message}");
            return null;
        }
    }

    private async Task<DiscogsApi.Release?> GetReleaseAsync(int releaseId)
    {
        await RateLimitAsync();
        var response = await _httpClient.GetAsync($"{DiscogsApi.BaseUrl}/releases/{releaseId}");
        if (!response.IsSuccessStatusCode) return null;
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<DiscogsApi.Release>(json, JsonOptions);
    }

    private async Task<DiscogsApi.MasterRelease?> GetMasterReleaseAsync(int masterId)
    {
        await RateLimitAsync();
        var response = await _httpClient.GetAsync($"{DiscogsApi.BaseUrl}/masters/{masterId}");
        if (!response.IsSuccessStatusCode) return null;
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<DiscogsApi.MasterRelease>(json, JsonOptions);
    }

    private static DiscogsApi.Image? SelectBestImage(List<DiscogsApi.Image> images, int minSize)
    {
        // Strategy 1: Filter out obvious non-cover images
        var validImages = images
            .Where(i => i.Width >= minSize && i.Height >= minSize)
            .Where(i => IsLikelyAlbumCover(i))
            .Where(i => !IsLikelyMediaScan(i))
            .ToList();

        // Strategy 2: Prefer "primary" type - Discogs guidelines state this should be front cover
        var primary = validImages
            .Where(i => i.Type == "primary")
            .OrderByDescending(i => i.Width * i.Height)
            .FirstOrDefault();

        if (primary != null) return primary;

        // Strategy 3: Fall back to "secondary" images, avoiding anything suspicious
        var secondary = validImages
            .Where(i => i.Type == "secondary")
            .OrderByDescending(i => i.Width * i.Height)
            .FirstOrDefault();

        if (secondary != null) return secondary;

        // Strategy 4: Last resort - any valid image
        return validImages
            .OrderByDescending(i => i.Width * i.Height)
            .FirstOrDefault();
    }

    /// <summary>
    /// Checks if an image is likely an album cover (square aspect ratio) vs CD photo
    /// </summary>
    private static bool IsLikelyAlbumCover(DiscogsApi.Image image)
    {
        if (image.Width == 0 || image.Height == 0) return true; // Can't tell, allow it
        
        // Calculate aspect ratio
        var aspectRatio = (double)image.Width / image.Height;
        
        // Album covers are square (aspect ratio ~1.0), allow 5% tolerance
        // CD photos are often rectangular (jewel case) or have borders
        var isSquare = aspectRatio >= 0.95 && aspectRatio <= 1.05;
        
        return isSquare;
    }

    /// <summary>
    /// Checks if image URL patterns suggest it's a media scan (CD/vinyl photo)
    /// </summary>
    private static bool IsLikelyMediaScan(DiscogsApi.Image image)
    {
        var url = image.Uri?.ToLowerInvariant() ?? "";
        
        // Discogs internal naming patterns for media images
        if (url.Contains("-medium-") || url.Contains("_medium_"))
            return true;
            
        return false;
    }

    private async Task<(byte[] data, string mimeType, int width, int height)?> DownloadImageAsync(DiscogsApi.Image image)
    {
        try
        {
            await RateLimitAsync();
            
            var url = image.Uri;
            if (string.IsNullOrEmpty(url)) return null;

            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;

            var imageData = await response.Content.ReadAsByteArrayAsync();
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";

            if (TryGetImageDimensions(imageData, out var width, out var height))
            {
                // White corners heuristic: CD scans on white background have white corners
                if (HasWhiteCorners(imageData))
                {
                    ConsoleUI.WriteInfo("Discogs: Skipping image (detected CD scan with white corners)");
                    return null;
                }
                
                return (imageData, contentType, width, height);
            }

            return (imageData, contentType, image.Width, image.Height);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Checks if all four corners of an image are white - indicates a CD/vinyl scan on white background
    /// </summary>
    private static bool HasWhiteCorners(byte[] imageData)
    {
        try
        {
            using var ms = new MemoryStream(imageData);
            using var bitmap = new Bitmap(ms);
            
            // Check the four corner pixels
            var corners = new[]
            {
                bitmap.GetPixel(0, 0),                                    // Top Left
                bitmap.GetPixel(bitmap.Width - 1, 0),                     // Top Right
                bitmap.GetPixel(0, bitmap.Height - 1),                    // Bottom Left
                bitmap.GetPixel(bitmap.Width - 1, bitmap.Height - 1)      // Bottom Right
            };

            // If all corners are near-white (R,G,B > 250), it's likely a scan on white background
            return corners.All(c => c.R > 250 && c.G > 250 && c.B > 250);
        }
        catch
        {
            return false; // Can't check, assume it's OK
        }
    }

    private static bool TryGetImageDimensions(byte[] imageData, out int width, out int height)
    {
        try
        {
            using var ms = new MemoryStream(imageData);
            using var image = Image.FromStream(ms);
            width = image.Width;
            height = image.Height;
            return true;
        }
        catch
        {
            width = 0;
            height = 0;
            return false;
        }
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

    /// <summary>
    /// Fuzzy album matching that handles compound words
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

        var normalizedExpected = NormalizeForComparison(expected);
        var normalizedActual = NormalizeForComparison(albumPart);

        if (normalizedExpected == normalizedActual) return true;

        // Try with compound word split
        var splitExpected = NormalizeForComparison(SplitCompoundWords(expected));
        if (splitExpected == normalizedActual) return true;

        // Word-based matching
        var expectedWords = splitExpected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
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

    private static string ExtractArtistFromTitle(string? title)
    {
        if (string.IsNullOrEmpty(title)) return "";
        var dashIndex = title.IndexOf(" - ");
        return dashIndex > 0 ? title[..dashIndex].Trim() : "";
    }

    /// <summary>
    /// Split compound words like "Selfportrait" → "Self Portrait"
    /// </summary>
    private static string SplitCompoundWords(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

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

        return System.Text.RegularExpressions.Regex.Replace(text, @"(?<!^)(?=[A-Z])", " ");
    }

    private async Task<List<DiscogsApi.SearchResult>> SearchReleasesAsync(string artist, string album, int? yearHint)
    {
        await RateLimitAsync();

        try
        {
            var url = $"{DiscogsApi.BaseUrl}/database/search?artist={Uri.EscapeDataString(artist)}&release_title={Uri.EscapeDataString(album)}&type=master&per_page=10";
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
        catch
        {
            return [];
        }
    }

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
