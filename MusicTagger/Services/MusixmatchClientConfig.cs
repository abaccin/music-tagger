namespace MusicTagger.Services;

/// <summary>
/// Configuration for Musixmatch API client
/// </summary>
public static class MusixmatchClientConfig
{
    /// <summary>
    /// Get API key from environment variable or return null if not configured
    /// </summary>
    public static string? ApiKey => Environment.GetEnvironmentVariable("MUSIXMATCH_API_KEY");

    /// <summary>
    /// Check if Musixmatch is configured
    /// </summary>
    public static bool IsConfigured => !string.IsNullOrEmpty(ApiKey);
}
