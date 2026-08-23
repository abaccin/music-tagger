using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class ExtractCoverCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to audio file" };
        var outputOption = new Option<string?>("--output") { Description = "Output file path (default: cover.jpg in same folder)" };

        var command = new Command("extract-cover", "Extract embedded cover art from audio file");
        command.Arguments.Add(pathArg);
        command.Options.Add(outputOption);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var output = parseResult.GetValue(outputOption);

            var tagService = new TagService();
            var fullPath = Path.GetFullPath(path);

            if (!File.Exists(fullPath))
            {
                ConsoleUI.WriteError($"File not found: {path}");
                return 1;
            }

            var artData = tagService.GetEmbeddedArt(fullPath, out var mimeType);
            if (artData == null)
            {
                ConsoleUI.WriteWarning("No embedded cover art found");
                return 1;
            }

            var extension = mimeType switch
            {
                "image/png" => ".png",
                _ => ".jpg"
            };

            var outputPath = output ?? Path.Combine(
                Path.GetDirectoryName(fullPath)!,
                $"cover{extension}");

            File.WriteAllBytes(outputPath, artData);
            ConsoleUI.WriteSuccess($"Extracted cover art to: {outputPath}");
            return 0;
        });

        return command;
    }
}
