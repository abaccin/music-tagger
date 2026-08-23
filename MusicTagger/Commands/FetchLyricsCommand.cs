using System.CommandLine;
using MusicTagger.Services;

namespace MusicTagger.Commands;

public static class FetchLyricsCommand
{
    public static Command Create()
    {
        var pathArg = new Argument<string>("path") { Description = "Path to album folder or audio file" };
        var forceOption = new Option<bool>("--force") { Description = "Overwrite existing lyrics", DefaultValueFactory = _ => false };
        var dryRunOption = new Option<bool>("--dry-run") { Description = "Preview changes without writing", DefaultValueFactory = _ => false };

        var command = new Command("fetch-lyrics", "Fetch and embed lyrics from online sources");
        command.Arguments.Add(pathArg);
        command.Options.Add(forceOption);
        command.Options.Add(dryRunOption);

        command.SetAction(async parseResult =>
        {
            var path = parseResult.GetValue(pathArg)!;
            var force = parseResult.GetValue(forceOption);
            var dryRun = parseResult.GetValue(dryRunOption);

            var fullPath = Path.GetFullPath(path);
            var tagService = new TagService();

            if (dryRun)
            {
                ConsoleUI.WriteDryRunBanner();
            }

            // Check if path is a file or folder
            List<string> files;
            if (File.Exists(fullPath))
            {
                if (!tagService.IsSupportedFile(fullPath))
                {
                    ConsoleUI.WriteError($"Unsupported file format: {Path.GetExtension(fullPath)}", 0);
                    return 1;
                }
                files = [fullPath];
            }
            else if (Directory.Exists(fullPath))
            {
                files = tagService.GetAudioFiles(fullPath).ToList();
                if (files.Count == 0)
                {
                    ConsoleUI.WriteError("No audio files found in folder", 0);
                    return 1;
                }
            }
            else
            {
                ConsoleUI.WriteError($"Path not found: {path}", 0);
                return 1;
            }

            ConsoleUI.WriteInfo($"Processing {files.Count} file(s)...");

            using var lyricsService = new LyricsService();
            var status = lyricsService.GetProviderStatus();
            
            ConsoleUI.WriteInfo($"Providers: LRCLIB{(status.MusixmatchAvailable ? " + Musixmatch" : "")}");

            var found = 0;
            var skipped = 0;
            var notFound = 0;
            var instrumental = 0;

            foreach (var file in files)
            {
                var fileName = Path.GetFileName(file);
                var track = tagService.ReadTags(file);

                // Skip if already has lyrics and not forcing
                if (track.HasLyrics && !force)
                {
                    ConsoleUI.WriteSkip($"{fileName} (has lyrics, use --force to overwrite)", 2);
                    skipped++;
                    continue;
                }

                if (string.IsNullOrEmpty(track.Title) || string.IsNullOrEmpty(track.Artist))
                {
                    ConsoleUI.WriteWarning($"{fileName} (missing title or artist tags)", 2);
                    notFound++;
                    continue;
                }

                Console.Write($"  🔍 {fileName}...");

                var durationSeconds = track.Duration.TotalSeconds > 0 ? (int?)track.Duration.TotalSeconds : null;
                var result = await lyricsService.FetchLyricsAsync(track.Artist, track.Title, track.Album, durationSeconds);

                if (result == null)
                {
                    Console.WriteLine(" ❌ Not found");
                    notFound++;
                    continue;
                }

                if (result.IsInstrumental)
                {
                    Console.WriteLine($" 🎵 Instrumental ({result.Source})");
                    instrumental++;
                    continue;
                }

                if (!dryRun)
                {
                    tagService.WriteLyrics(file, result.Lyrics!);
                }

                Console.WriteLine($" ✅ Found ({result.Source})");
                found++;
            }

            Console.WriteLine();
            ConsoleUI.WriteInfo($"Summary: {found} found, {skipped} skipped, {notFound} not found, {instrumental} instrumental");

            return 0;
        });

        return command;
    }
}
