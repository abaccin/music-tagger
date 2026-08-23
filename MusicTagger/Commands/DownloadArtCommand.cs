using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class DownloadArtCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to album folder" };
        var minSizeOption = new Option<int>("--min-size") { Description = "Minimum image dimension in pixels", DefaultValueFactory = _ => 1000 };

        var command = new Command("download-art", "Download cover art from Cover Art Archive");
        command.Arguments.Add(pathArg);
        command.Options.Add(minSizeOption);

        command.SetAction(async parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var minSize = parseResult.GetValue(minSizeOption);

            var tagService = new TagService();
            var coverArtService = new CoverArtService(tagService) { MinimumDimension = minSize };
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

            // Try to get MusicBrainz release ID from tags
            var firstTrack = tagService.ReadTags(files[0]);
            var releaseIdStr = firstTrack.MusicBrainzReleaseId;

            if (string.IsNullOrEmpty(releaseIdStr) || !Guid.TryParse(releaseIdStr, out var releaseId))
            {
                ConsoleUI.WriteWarning("No MusicBrainz Release ID found in tags.");
                ConsoleUI.WriteInfo("Run 'autotag' first or manually set the MusicBrainz Release ID.");

                // Try local art as fallback
                var localArt = coverArtService.FindLocalCoverArt(fullPath);
                if (localArt != null)
                {
                    ConsoleUI.WriteInfo("Found local cover art, using that instead...");
                    try
                    {
                        coverArtService.ProcessCoverArt(fullPath, localArt.Value.data, localArt.Value.mimeType);
                        ConsoleUI.WriteSuccess("Cover art embedded and saved!");
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error: {ex.Message}");
                        return 1;
                    }
                }
                return 1;
            }

            ConsoleUI.WriteInfo($"Fetching cover art for release: {releaseId}");

            var caaService = new CoverArtArchiveService();
            var result = await caaService.GetFrontCoverAsync(releaseId, minSize);

            if (result == null)
            {
                // Try direct front cover fetch
                var frontData = await caaService.FetchFrontAsync(releaseId);
                if (frontData != null)
                {
                    result = (frontData, "image/jpeg");
                }
            }

            if (result == null)
            {
                ConsoleUI.WriteWarning("No cover art found on Cover Art Archive");

                // Try local art as fallback
                var localArt = coverArtService.FindLocalCoverArt(fullPath);
                if (localArt != null)
                {
                    ConsoleUI.WriteInfo("Using local cover art as fallback...");
                    try
                    {
                        coverArtService.ProcessCoverArt(fullPath, localArt.Value.data, localArt.Value.mimeType);
                        ConsoleUI.WriteSuccess("Cover art embedded and saved!");
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error: {ex.Message}");
                        return 1;
                    }
                }
                return 1;
            }

            var (imageData, mimeType) = result.Value;
            ConsoleUI.WriteInfo($"Downloaded cover art ({imageData.Length / 1024}KB)");

            if (!coverArtService.ValidateImageSize(imageData, out var width, out var height))
            {
                ConsoleUI.WriteWarning($"Image size {width}x{height} is below minimum {minSize}x{minSize}");

                // Try local art as fallback
                var localArt = coverArtService.FindLocalCoverArt(fullPath);
                if (localArt != null && coverArtService.ValidateImageSize(localArt.Value.data, out _, out _))
                {
                    ConsoleUI.WriteInfo("Using local cover art instead (larger size)...");
                    (imageData, mimeType) = localArt.Value;
                }
            }

            try
            {
                coverArtService.ProcessCoverArt(fullPath, imageData, mimeType);
                ConsoleUI.WriteSuccess("Cover art embedded and saved to folder.jpg, cover.jpg, album.jpg");
                return 0;
            }
            catch (Exception ex)
            {
                ConsoleUI.WriteError($"Error: {ex.Message}");
                return 1;
            }
        });

        return command;
    }
}
