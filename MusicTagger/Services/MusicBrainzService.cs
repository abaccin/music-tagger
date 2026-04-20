using MetaBrainz.MusicBrainz;
using MetaBrainz.MusicBrainz.Interfaces.Entities;
using MetaBrainz.MusicBrainz.Interfaces.Searches;
using MusicTagger.Models;

namespace MusicTagger.Services;

public class MusicBrainzService : IDisposable
{
    private readonly Query _query;
    private DateTime _lastRequestTime = DateTime.MinValue;
    private readonly TimeSpan _rateLimitDelay = TimeSpan.FromSeconds(1.1);

    public MusicBrainzService()
    {
        _query = new Query("MusicTagger", "1.0.0", "https://github.com/musictagger");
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

    public async Task<IReadOnlyList<ISearchResult<IRelease>>> SearchReleaseAsync(
        string album, string? artist = null, int limit = 5)
    {
        await RateLimitAsync();

        var query = $"release:{album}";
        if (!string.IsNullOrEmpty(artist))
        {
            query += $" AND artist:{artist}";
        }

        var results = await _query.FindReleasesAsync(query, limit);
        return results.Results;
    }

    public async Task<IRelease?> GetReleaseAsync(Guid releaseId, Include inc = Include.None)
    {
        await RateLimitAsync();
        try
        {
            return await _query.LookupReleaseAsync(releaseId,
                inc | Include.Artists | Include.Recordings | Include.ReleaseGroups);
        }
        catch
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ISearchResult<IRecording>>> SearchRecordingAsync(
        string title, string? artist = null, string? album = null, int limit = 5)
    {
        await RateLimitAsync();

        var query = $"recording:{title}";
        if (!string.IsNullOrEmpty(artist))
        {
            query += $" AND artist:{artist}";
        }
        if (!string.IsNullOrEmpty(album))
        {
            query += $" AND release:{album}";
        }

        var results = await _query.FindRecordingsAsync(query, limit);
        return results.Results;
    }

    public AlbumInfo MapReleaseToAlbum(IRelease release, string folderPath)
    {
        var album = new AlbumInfo
        {
            FolderPath = folderPath,
            Name = release.Title ?? string.Empty,
            Artist = release.ArtistCredit?.FirstOrDefault()?.Artist?.Name ?? string.Empty,
            MusicBrainzReleaseId = release.Id.ToString(),
            MusicBrainzReleaseGroupId = release.ReleaseGroup?.Id.ToString() ?? string.Empty
        };

        // Prefer the original release year from the Release Group (first release date)
        // This avoids picking reissue dates (e.g., 2015 reissue of a 1980 album)
        if (release.ReleaseGroup?.FirstReleaseDate?.Year != null)
        {
            album.Year = (uint)release.ReleaseGroup.FirstReleaseDate.Year.Value;
        }
        // Fall back to this specific release's date
        else if (release.Date?.Year != null)
        {
            album.Year = (uint)release.Date.Year.Value;
        }

        return album;
    }

    public TrackInfo MapRecordingToTrack(IRecording recording, IRelease? release, string filePath)
    {
        var track = new TrackInfo
        {
            FilePath = filePath,
            Title = recording.Title ?? string.Empty,
            Artist = recording.ArtistCredit?.FirstOrDefault()?.Artist?.Name ?? string.Empty,
            MusicBrainzTrackId = recording.Id.ToString(),
            Comment = "HPEv"
        };

        if (release != null)
        {
            track.Album = release.Title ?? string.Empty;
            track.AlbumArtist = release.ArtistCredit?.FirstOrDefault()?.Artist?.Name ?? track.Artist;
            track.MusicBrainzReleaseId = release.Id.ToString();

            // Prefer the original release year from the Release Group
            if (release.ReleaseGroup?.FirstReleaseDate?.Year != null)
            {
                track.Year = (uint)release.ReleaseGroup.FirstReleaseDate.Year.Value;
            }
            else if (release.Date?.Year != null)
            {
                track.Year = (uint)release.Date.Year.Value;
            }
        }

        if (recording.Length.HasValue)
        {
            track.Duration = recording.Length.Value;
        }

        return track;
    }

    public void Dispose()
    {
        _query.Dispose();
        GC.SuppressFinalize(this);
    }
}
