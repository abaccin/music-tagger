using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class EmbedArtCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to album folder" };
        var imageOption = new Option<string?>("--image") { Description = "Path to image file (auto-detects folder.jpg, cover.jpg if not specified)" };
        var minSizeOption = new Option<int>("--min-size") { Description = "Minimum image dimension in pixels", DefaultValueFactory = _ => 1000 };

        var command = new Command("embed-art", "Embed cover art into audio files");
        command.Arguments.Add(pathArg);
        command.Options.Add(imageOption);
        command.Options.Add(minSizeOption);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var image = parseResult.GetValue(imageOption);
            var minSize = parseResult.GetValue(minSizeOption);

            var tagService = new TagService();
            var coverArtService = new CoverArtService(tagService) { MinimumDimension = minSize };
            var fullPath = Path.GetFullPath(path);

            if (!Directory.Exists(fullPath))
            {
                ConsoleUI.WriteError($"Folder not found: {path}");
                return 1;
            }

            byte[] imageData;
            string mimeType;

            if (!string.IsNullOrEmpty(image))
            {
                var imagePath = Path.GetFullPath(image);
                if (!File.Exists(imagePath))
                {
                    ConsoleUI.WriteError($"Image not found: {image}");
                    return 1;
                }

                imageData = File.ReadAllBytes(imagePath);
                mimeType = Path.GetExtension(imagePath).ToLowerInvariant() == ".png"
                    ? "image/png"
                    : "image/jpeg";
            }
            else
            {
                var found = coverArtService.FindLocalCoverArt(fullPath);
                if (found == null)
                {
                    ConsoleUI.WriteError("No cover art found. Use --image to specify a file.");
                    return 1;
                }

                (imageData, mimeType) = found.Value;
                ConsoleUI.WriteInfo("Found local cover art");
            }

            if (!coverArtService.ValidateImageSize(imageData, out var width, out var height))
            {
                ConsoleUI.WriteWarning($"Image size {width}x{height} is below minimum {minSize}x{minSize}");
                return 1;
            }

            ConsoleUI.WriteInfo($"Image size: {width}x{height}");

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
