using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class AutoTagCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to album folder" };
        var artistOption = new Option<string?>("--artist") { Description = "Artist name hint for better matching" };
        var interactiveOption = new Option<bool>("--interactive") { Description = "Confirm before applying tags", DefaultValueFactory = _ => true };

        var command = new Command("autotag", "Auto-tag album using MusicBrainz");
        command.Arguments.Add(pathArg);
        command.Options.Add(artistOption);
        command.Options.Add(interactiveOption);

        command.SetAction(async parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var artist = parseResult.GetValue(artistOption);
            var interactive = parseResult.GetValue(interactiveOption);

            var tagService = new TagService();
            var fullPath = Path.GetFullPath(path);

            if (!Directory.Exists(fullPath))
            {
                ConsoleUI.WriteError($"Folder not found: {path}");
                return 1;
            }

            var files = tagService.GetAudioFiles(fullPath).ToList();
            if (files.Count == 0)
            {
                ConsoleUI.WriteError("No audio files found");
                return 1;
            }

            // Get album info from first file
            var firstTrack = tagService.ReadTags(files[0]);
            var albumName = firstTrack.Album;
            var artistName = artist ?? firstTrack.AlbumArtist ?? firstTrack.Artist;

            if (string.IsNullOrEmpty(albumName))
            {
                albumName = Path.GetFileName(fullPath);
            }

            ConsoleUI.WriteInfo($"Searching MusicBrainz for: \"{albumName}\" by \"{artistName}\"");

            using var mbService = new MusicBrainzService();
            var results = await mbService.SearchReleaseAsync(albumName, artistName);

            if (results.Count == 0)
            {
                ConsoleUI.WriteWarning("No matches found on MusicBrainz");
                return 1;
            }

            ConsoleUI.WriteInfo($"Found {results.Count} potential matches:");

            for (var i = 0; i < results.Count; i++)
            {
                var result = results[i];
                var release = result.Item;
                var releaseArtist = release.ArtistCredit?.FirstOrDefault()?.Artist?.Name ?? "Unknown";
                var score = result.Score;
                ConsoleUI.WriteInfo($"[{i + 1}] {release.Title} by {releaseArtist} ({release.Date?.Year}) - Score: {score}%", 2);
            }

            if (interactive)
            {
                Console.Write("\nSelect release (1-{0}) or 0 to cancel: ", results.Count);
                var input = Console.ReadLine();
                if (!int.TryParse(input, out var selection) || selection < 1 || selection > results.Count)
                {
                    ConsoleUI.WriteWarning("Cancelled");
                    return 0;
                }

                var selectedRelease = results[selection - 1].Item;
                await ApplyTagsFromRelease(mbService, tagService, selectedRelease.Id, fullPath, files);
            }
            else
            {
                // Auto-select best match
                var bestMatch = results[0].Item;
                ConsoleUI.WriteInfo($"Auto-selecting: {bestMatch.Title}");
                await ApplyTagsFromRelease(mbService, tagService, bestMatch.Id, fullPath, files);
            }
            return 0;
        });

        return command;
    }

    private static async Task ApplyTagsFromRelease(
        MusicBrainzService mbService,
        TagService tagService,
        Guid releaseId,
        string folderPath,
        List<string> files)
    {
        ConsoleUI.WriteInfo("Fetching release details...");

        var release = await mbService.GetReleaseAsync(releaseId);
        if (release == null)
        {
            ConsoleUI.WriteError("Failed to fetch release details");
            return;
        }

        var album = mbService.MapReleaseToAlbum(release, folderPath);
        ConsoleUI.WriteInfo($"Album: {album.Name}");
        ConsoleUI.WriteInfo($"Artist: {album.Artist}");
        ConsoleUI.WriteInfo($"Year: {album.Year}");
        ConsoleUI.WriteInfo($"MusicBrainz Release ID: {album.MusicBrainzReleaseId}");

        // Sort files by name for track matching
        var sortedFiles = files.OrderBy(f => f).ToList();

        ConsoleUI.WriteInfo($"Applying tags to {sortedFiles.Count} files...");

        for (var i = 0; i < sortedFiles.Count; i++)
        {
            var file = sortedFiles[i];
            var trackNum = (uint)(i + 1);

            try
            {
                var track = tagService.ReadTags(file);
                track.Album = album.Name;
                track.AlbumArtist = album.Artist;
                track.Year = album.Year;
                track.TrackNumber = trackNum;
                track.TrackCount = (uint)sortedFiles.Count;
                track.MusicBrainzReleaseId = album.MusicBrainzReleaseId;

                tagService.WriteTags(track);
                ConsoleUI.WriteSuccess($"{trackNum:D2}. {track.Title}", 2);
            }
            catch (Exception ex)
            {
                ConsoleUI.WriteError($"Error: {Path.GetFileName(file)} - {ex.Message}", 2);
            }
        }

        ConsoleUI.WriteSuccess("Auto-tagging complete!");
    }
}
