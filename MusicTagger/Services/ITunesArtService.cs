using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MusicTagger.Services;

public class ITunesArtService
{
    private static readonly HttpClient _httpClient = new()
    {
        DefaultRequestHeaders = { { "User-Agent", "MusicTagger/1.0.0" } }
    };
    private const string SearchUrl = "https://itunes.apple.com/search?entity=album&country=US&term=";

    public async Task<(byte[] data, string mimeType, int width, int height)?> SearchAndDownloadAsync(
        string artist, string album, int minSize = 500)
    {
        try
        {
            // Clean up search terms
            var cleanArtist = CleanSearchTerm(artist);
            var cleanAlbum = CleanSearchTerm(album);
            var searchTerm = Uri.EscapeDataString($"\"{cleanArtist}\" \"{cleanAlbum}\"");

            var response = await _httpClient.GetAsync($"{SearchUrl}{searchTerm}");
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var searchResult = JsonSerializer.Deserialize<ITunesSearchResult>(json);

            if (searchResult?.Results == null || searchResult.Results.Count == 0)
            {
                return null;
            }

            // Try each result - only use if album name is similar enough
            foreach (var result in searchResult.Results)
            {
                // Validate album name matches (at least 50% similar)
                if (!IsAlbumMatch(album, result.CollectionName))
                {
                    continue;
                }

                var imageUrl = await GetBestImageUrlAsync(result.ArtworkUrl100);
                if (imageUrl == null) continue;

                var imageResponse = await _httpClient.GetAsync(imageUrl);
                if (!imageResponse.IsSuccessStatusCode) continue;

                var imageData = await imageResponse.Content.ReadAsByteArrayAsync();
                var contentType = imageResponse.Content.Headers.ContentType?.MediaType ?? "image/jpeg";

                // Check image size
                if (TryGetImageDimensions(imageData, out var width, out var height))
                {
                    if (width >= minSize && height >= minSize)
                    {
                        return (imageData, contentType, width, height);
                    }
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"iTunes error: {ex.Message}");
            return null;
        }
    }

    private async Task<string?> GetBestImageUrlAsync(string? artworkUrl100)
    {
        if (string.IsNullOrEmpty(artworkUrl100)) return null;

        // Extract base URL by removing size specification
        // Example: https://is1-ssl.mzstatic.com/image/.../100x100bb.jpg
        var match = Regex.Match(artworkUrl100, @"^(?<base>.+)100x100.+\.jpg$", RegexOptions.IgnoreCase);
        if (!match.Success) return null;

        var baseUrl = match.Groups["base"].Value;

        // Try sizes in order of preference (largest first)
        string[] sizes = [
            "jpg",              // Original full size
            "5000x5000-100.jpg",
            "5000x5000-75.jpg",
            "1200x1200-75.jpg",
            "600x600-75.jpg"
        ];

        foreach (var size in sizes)
        {
            var testUrl = baseUrl + size;
            if (await CheckUrlExistsAsync(testUrl))
            {
                return testUrl;
            }
        }

        // Fallback to original URL with larger size
        return artworkUrl100.Replace("100x100", "600x600");
    }

    private async Task<bool> CheckUrlExistsAsync(string url)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            var response = await _httpClient.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static string CleanSearchTerm(string term)
    {
        return Regex.Replace(term, @"[&.'"";:?!]", "");
    }

    private static bool IsAlbumMatch(string searchAlbum, string? resultAlbum)
    {
        if (string.IsNullOrEmpty(resultAlbum)) return false;
        
        // Normalize both strings
        var search = NormalizeForComparison(searchAlbum);
        var result = NormalizeForComparison(resultAlbum);
        
        // Exact match
        if (search == result)
            return true;
        
        // Check word-based matching - all search words must be present
        var searchWords = search.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2).ToHashSet();
        var resultWords = result.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2).ToHashSet();
        
        if (searchWords.Count == 0)
            return false;
        
        // All search words must be present in result
        var matchingWords = searchWords.Count(w => resultWords.Contains(w));
        if (matchingWords < searchWords.Count)
            return false;
        
        // Reject if result has extra problematic words
        var extraWords = resultWords.Except(searchWords).ToList();
        var problematicTerms = new[] { "canta", "sings", "live", "tribute", "cover", "remix", "bootleg", "demo", "sessions", "best", "greatest", "hits", "collection" };
        if (extraWords.Any(w => problematicTerms.Contains(w)))
            return false;
        
        return true;
    }

    private static string NormalizeForComparison(string text)
    {
        // Remove common prefixes/suffixes, punctuation, normalize case
        var normalized = text.ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"[\(\)\[\]&.'"";:?!\-]", " ");
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();
        return normalized;
    }

    private static bool TryGetImageDimensions(byte[] imageData, out int width, out int height)
    {
        try
        {
            using var ms = new MemoryStream(imageData);
            using var image = System.Drawing.Image.FromStream(ms);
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

    // JSON models
    private class ITunesSearchResult
    {
        [JsonPropertyName("resultCount")]
        public int ResultCount { get; set; }

        [JsonPropertyName("results")]
        public List<ITunesAlbum>? Results { get; set; }
    }

    private class ITunesAlbum
    {
        [JsonPropertyName("artistName")]
        public string? ArtistName { get; set; }

        [JsonPropertyName("collectionName")]
        public string? CollectionName { get; set; }

        [JsonPropertyName("artworkUrl100")]
        public string? ArtworkUrl100 { get; set; }

        [JsonPropertyName("collectionViewUrl")]
        public string? CollectionViewUrl { get; set; }
    }
}
