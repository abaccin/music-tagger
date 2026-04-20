using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MusicTagger.Services;

public class DeezerArtService : IDisposable
{
    private readonly HttpClient _httpClient;
    private const string SearchUrl = "https://api.deezer.com/search/album?q=";

    public DeezerArtService()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("MusicTagger/1.0.0");
    }

    public async Task<(byte[] data, string mimeType, int width, int height)?> SearchAndDownloadAsync(
        string artist, string album, int minSize = 500)
    {
        try
        {
            // Clean up search terms
            var cleanArtist = CleanSearchTerm(artist);
            var cleanAlbum = CleanSearchTerm(album);
            var searchTerm = Uri.EscapeDataString($"{cleanArtist} {cleanAlbum}");

            var response = await _httpClient.GetAsync($"{SearchUrl}{searchTerm}");
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var searchResult = JsonSerializer.Deserialize<DeezerSearchResult>(json);

            if (searchResult?.Data == null || searchResult.Data.Count == 0)
            {
                return null;
            }

            // Try each result - only use if album name is similar enough
            foreach (var result in searchResult.Data)
            {
                // Validate album name matches
                if (!IsAlbumMatch(album, result.Title))
                {
                    continue;
                }

                var imageId = await GetImageIdAsync(result.Cover);
                if (imageId == null) continue;

                // Try sizes from largest to smallest
                int[] sizes = [1400, 1200, 1000, 800, 500];
                
                foreach (var size in sizes)
                {
                    if (size < minSize) continue;
                    
                    var imageUrl = $"https://cdn-images.deezer.com/images/cover/{imageId}/{size}x{size}-000000-0-0-0.png";
                    var imageResponse = await _httpClient.GetAsync(imageUrl);
                    
                    if (!imageResponse.IsSuccessStatusCode) continue;

                    var imageData = await imageResponse.Content.ReadAsByteArrayAsync();
                    
                    // Verify it's a valid image (not error page)
                    if (imageData.Length < 1000) continue;
                    
                    return (imageData, "image/png", size, size);
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"Deezer error: {ex.Message}");
            return null;
        }
    }

    private async Task<string?> GetImageIdAsync(string? coverUrl)
    {
        if (string.IsNullOrEmpty(coverUrl)) return null;

        try
        {
            // Follow redirect to get actual image URL with ID
            using var request = new HttpRequestMessage(HttpMethod.Head, coverUrl);
            var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            
            var finalUrl = response.RequestMessage?.RequestUri?.ToString() ?? coverUrl;
            
            // Extract ID from URL like: https://cdn-images.deezer.com/images/cover/ID/...
            var match = Regex.Match(finalUrl, @"cover/(?<id>[^/]+)/", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups["id"].Value : null;
        }
        catch
        {
            return null;
        }
    }

    private static string CleanSearchTerm(string term)
    {
        return Regex.Replace(term, @"[&.'"";:?!]", "");
    }

    private static bool IsAlbumMatch(string searchAlbum, string? resultAlbum)
    {
        if (string.IsNullOrEmpty(resultAlbum)) return false;
        
        var search = NormalizeForComparison(searchAlbum);
        var result = NormalizeForComparison(resultAlbum);
        
        // Exact match
        if (search == result)
            return true;
        
        // All search words must be present in result
        var searchWords = search.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2).ToHashSet();
        var resultWords = result.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2).ToHashSet();
        
        if (searchWords.Count == 0)
            return false;
        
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
        var normalized = text.ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"[\(\)\[\]&.'"";:?!\-]", " ");
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();
        return normalized;
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }

    // JSON models
    private class DeezerSearchResult
    {
        [JsonPropertyName("data")]
        public List<DeezerAlbum>? Data { get; set; }

        [JsonPropertyName("total")]
        public int Total { get; set; }
    }

    private class DeezerAlbum
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("link")]
        public string? Link { get; set; }

        [JsonPropertyName("cover")]
        public string? Cover { get; set; }

        [JsonPropertyName("cover_big")]
        public string? CoverBig { get; set; }

        [JsonPropertyName("cover_xl")]
        public string? CoverXl { get; set; }

        [JsonPropertyName("artist")]
        public DeezerArtist? Artist { get; set; }
    }

    private class DeezerArtist
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }
}
