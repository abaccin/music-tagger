using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class FlattenCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to artist folder" };
        var dryRunOption = new Option<bool>("--dry-run") { Description = "Preview changes without moving", DefaultValueFactory = _ => false };

        var command = new Command("flatten", "Flatten artist subfolders to single level");
        command.Arguments.Add(pathArg);
        command.Options.Add(dryRunOption);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var dryRun = parseResult.GetValue(dryRunOption);

            var tagService = new TagService();
            var fileOrganizer = new FileOrganizer(tagService);
            var fullPath = Path.GetFullPath(path);

            if (!Directory.Exists(fullPath))
            {
                ConsoleUI.WriteError($"Folder not found: {path}");
                return 1;
            }

            if (dryRun)
            {
                ConsoleUI.WriteDryRunBanner();
            }

            ConsoleUI.WriteInfo($"Flattening subfolders in: {fullPath}");
            fileOrganizer.FlattenArtistSubfolders(fullPath, dryRun);
            ConsoleUI.WriteSuccess("Flatten operation complete.");
            return 0;
        });

        return command;
    }
}
