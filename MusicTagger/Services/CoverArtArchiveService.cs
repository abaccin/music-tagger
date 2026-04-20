using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MusicTagger.Services;

public class CoverArtArchiveService
{
    private static readonly HttpClient _httpClient = new()
    {
        DefaultRequestHeaders = { { "User-Agent", "MusicTagger/1.0.0 (https://github.com/musictagger)" } }
    };
    private const string CaaBaseUrl = "https://coverartarchive.org/release/";

    public async Task<(byte[] data, string mimeType)?> GetFrontCoverAsync(Guid releaseId, int minSize = 500)
    {
        try
        {
            // First, get the list of images for this release
            var url = $"{CaaBaseUrl}{releaseId}";
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var caaResponse = JsonSerializer.Deserialize<CaaReleaseResponse>(json);

            if (caaResponse?.Images == null || caaResponse.Images.Count == 0)
            {
                return null;
            }

            // Find front cover first, then fall back to any image
            var frontImage = caaResponse.Images.FirstOrDefault(i => i.Front == true)
                          ?? caaResponse.Images.FirstOrDefault();

            if (frontImage == null)
            {
                return null;
            }

            // Download the full-size image
            var imageUrl = frontImage.Image?.Replace("http://", "https://");
            if (string.IsNullOrEmpty(imageUrl))
            {
                return null;
            }

            var imageResponse = await _httpClient.GetAsync(imageUrl);
            if (!imageResponse.IsSuccessStatusCode)
            {
                return null;
            }

            var imageData = await imageResponse.Content.ReadAsByteArrayAsync();
            var contentType = imageResponse.Content.Headers.ContentType?.MediaType ?? "image/jpeg";

            return (imageData, contentType);
        }
        catch (Exception ex)
        {
            ConsoleUI.WriteInfo($"CAA error: {ex.Message}");
            return null;
        }
    }

    public async Task<byte[]?> FetchFrontAsync(Guid releaseId)
    {
        try
        {
            // Direct front image URL
            var url = $"{CaaBaseUrl}{releaseId}/front";
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadAsByteArrayAsync();
        }
        catch
        {
            return null;
        }
    }

    // JSON response models
    private class CaaReleaseResponse
    {
        [JsonPropertyName("images")]
        public List<CaaImage>? Images { get; set; }

        [JsonPropertyName("release")]
        public string? Release { get; set; }
    }

    private class CaaImage
    {
        [JsonPropertyName("front")]
        public bool Front { get; set; }

        [JsonPropertyName("back")]
        public bool Back { get; set; }

        [JsonPropertyName("image")]
        public string? Image { get; set; }

        [JsonPropertyName("thumbnails")]
        public CaaThumbnails? Thumbnails { get; set; }

        [JsonPropertyName("types")]
        public List<string>? Types { get; set; }

        [JsonPropertyName("id")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public ulong Id { get; set; }
    }

    private class CaaThumbnails
    {
        [JsonPropertyName("small")]
        public string? Small { get; set; }

        [JsonPropertyName("large")]
        public string? Large { get; set; }

        [JsonPropertyName("250")]
        public string? Size250 { get; set; }

        [JsonPropertyName("500")]
        public string? Size500 { get; set; }

        [JsonPropertyName("1200")]
        public string? Size1200 { get; set; }
    }
}
