using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class SetTagCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to audio file or folder" };
        var tagOption = new Option<string>("--tag") { Description = "Tag name to set", Required = true };
        var valueOption = new Option<string>("--value") { Description = "Value to set", Required = true };
        var recursiveOption = new Option<bool>("--recursive") { Description = "Process subfolders", DefaultValueFactory = _ => false };

        var command = new Command("set-tag", "Set a specific tag on audio files");
        command.Arguments.Add(pathArg);
        command.Options.Add(tagOption);
        command.Options.Add(valueOption);
        command.Options.Add(recursiveOption);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var tag = parseResult.GetValue(tagOption)!;
            var value = parseResult.GetValue(valueOption)!;
            var recursive = parseResult.GetValue(recursiveOption);

            var tagService = new TagService();
            var fullPath = Path.GetFullPath(path);

            if (File.Exists(fullPath))
            {
                tagService.SetTag(fullPath, tag, value);
                ConsoleUI.WriteSuccess($"Set {tag}=\"{value}\" on {Path.GetFileName(fullPath)}");
            }
            else if (Directory.Exists(fullPath))
            {
                var files = tagService.GetAudioFiles(fullPath, recursive).ToList();
                ConsoleUI.WriteInfo($"Setting {tag}=\"{value}\" on {files.Count} files");

                foreach (var file in files)
                {
                    try
                    {
                        tagService.SetTag(file, tag, value);
                        ConsoleUI.WriteSuccess($"Updated {Path.GetFileName(file)}", 2);
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error: {Path.GetFileName(file)} - {ex.Message}", 2);
                    }
                }
            }
            else
            {
                ConsoleUI.WriteError($"Path not found: {path}");
                return 1;
            }

            return 0;
        });

        return command;
    }
}
