using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class CleanupCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to folder to clean" };
        var recursiveOption = new Option<bool>("--recursive") { Description = "Clean subfolders", DefaultValueFactory = _ => false };
        var dryRunOption = new Option<bool>("--dry-run") { Description = "Preview changes without deleting", DefaultValueFactory = _ => false };

        var command = new Command("cleanup", "Remove junk files and folders");
        command.Arguments.Add(pathArg);
        command.Options.Add(recursiveOption);
        command.Options.Add(dryRunOption);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var recursive = parseResult.GetValue(recursiveOption);
            var dryRun = parseResult.GetValue(dryRunOption);

            var cleanupService = new CleanupService();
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

            var (fileCount, folderCount) = cleanupService.CountJunk(fullPath, recursive);
            ConsoleUI.WriteInfo($"Found {fileCount} junk files and {folderCount} junk folders");

            if (fileCount == 0 && folderCount == 0)
            {
                ConsoleUI.WriteWarning("Nothing to clean");
                return 0;
            }

            cleanupService.CleanupFolder(fullPath, recursive, dryRun);
            ConsoleUI.WriteSuccess("Cleanup complete.");
            return 0;
        });

        return command;
    }
}
