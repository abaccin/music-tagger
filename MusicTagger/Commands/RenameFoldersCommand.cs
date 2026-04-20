using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class RenameFoldersCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to album folder" };
        var dryRunOption = new Option<bool>("--dry-run") { Description = "Preview changes without renaming", DefaultValueFactory = _ => false };

        var command = new Command("rename-folder", "Rename album folder to 'YYYY AlbumName' format");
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
                Console.WriteLine($"Folder not found: {path}");
                return 1;
            }

            if (dryRun)
            {
                Console.WriteLine("[DRY RUN - no changes will be made]");
            }

            fileOrganizer.RenameAlbumFolder(fullPath, dryRun);
            return 0;
        });

        return command;
    }
}
