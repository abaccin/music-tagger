namespace MusicTagger.Services;

/// <summary>
/// Configuration for Discogs API
/// </summary>
public class DiscogsClientConfig
{
    public string AuthToken { get; }

    public DiscogsClientConfig(string authToken)
    {
        AuthToken = authToken;
    }

    /// <summary>
    /// Default configuration with the app's auth token
    /// </summary>
    public static DiscogsClientConfig Default => new("npSldZoMinvAuZBzzZSgCWTlapMzbVQuFZavaWAH");
}
