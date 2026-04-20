using System.Text.Json;
using System.Text.Json.Serialization;

namespace MusicTagger.Services;

/// <summary>
/// Discogs API DTOs and client
/// </summary>
public static class DiscogsApi
{
    public const string BaseUrl = "https://api.discogs.com";

    // Search result from /database/search
    public class SearchResult
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("year")]
        public string? Year { get; set; }

        [JsonPropertyName("master_id")]
        public int? MasterId { get; set; }

        [JsonPropertyName("cover_image")]
        public string? CoverImage { get; set; }

        [JsonPropertyName("thumb")]
        public string? Thumb { get; set; }
    }

    public class SearchResponse
    {
        [JsonPropertyName("results")]
        public List<SearchResult> Results { get; set; } = [];
    }

    // Release from /releases/{id}
    public class Release
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; } = "";

        [JsonPropertyName("year")]
        public int Year { get; set; }

        [JsonPropertyName("master_id")]
        public int MasterId { get; set; }

        [JsonPropertyName("artists")]
        public List<Artist> Artists { get; set; } = [];

        [JsonPropertyName("genres")]
        public List<string> Genres { get; set; } = [];

        [JsonPropertyName("styles")]
        public List<string> Styles { get; set; } = [];

        [JsonPropertyName("tracklist")]
        public List<Track> Tracklist { get; set; } = [];

        [JsonPropertyName("images")]
        public List<Image> Images { get; set; } = [];
    }

    // Master release from /masters/{id}
    public class MasterRelease
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; } = "";

        [JsonPropertyName("year")]
        public int Year { get; set; }

        [JsonPropertyName("main_release")]
        public int MainReleaseId { get; set; }

        [JsonPropertyName("artists")]
        public List<Artist> Artists { get; set; } = [];

        [JsonPropertyName("genres")]
        public List<string> Genres { get; set; } = [];

        [JsonPropertyName("tracklist")]
        public List<Track> Tracklist { get; set; } = [];

        [JsonPropertyName("images")]
        public List<Image> Images { get; set; } = [];
    }

    public class Artist
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("join")]
        public string? Join { get; set; }
    }

    public class Track
    {
        [JsonPropertyName("position")]
        public string Position { get; set; } = "";

        [JsonPropertyName("title")]
        public string Title { get; set; } = "";

        [JsonPropertyName("duration")]
        public string? Duration { get; set; }

        [JsonPropertyName("type_")]
        public string Type { get; set; } = "";

        [JsonPropertyName("artists")]
        public List<Artist>? Artists { get; set; }
    }

    public class Image
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("uri")]
        public string Uri { get; set; } = "";

        [JsonPropertyName("uri150")]
        public string? Uri150 { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }
    }
}
