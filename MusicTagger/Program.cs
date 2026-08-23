using System.CommandLine;
using MusicTagger.Commands;
using MusicTagger.Services;

ConsoleUI.Configure(
    args.Contains("--verbose", StringComparer.OrdinalIgnoreCase),
    args.Contains("--quiet", StringComparer.OrdinalIgnoreCase),
    args.Contains("--no-color", StringComparer.OrdinalIgnoreCase));

var rootCommand = new RootCommand("MusicTagger - Tag, rename, and organize music files");
rootCommand.Options.Add(new Option<bool>("--verbose") { Description = "Show more detailed progress output" });
rootCommand.Options.Add(new Option<bool>("--quiet") { Description = "Only show errors and critical output" });
rootCommand.Options.Add(new Option<bool>("--no-color") { Description = "Disable ANSI color output" });
rootCommand.Subcommands.Add(SetTagCommand.Create());
rootCommand.Subcommands.Add(RenameTracksCommand.Create());
rootCommand.Subcommands.Add(ExtractCoverCommand.Create());
rootCommand.Subcommands.Add(EmbedArtCommand.Create());
rootCommand.Subcommands.Add(AutoTagCommand.Create());
rootCommand.Subcommands.Add(DownloadArtCommand.Create());
rootCommand.Subcommands.Add(CleanupCommand.Create());
rootCommand.Subcommands.Add(RenameFoldersCommand.Create());
rootCommand.Subcommands.Add(FlattenCommand.Create());
rootCommand.Subcommands.Add(NormalizeCommand.Create());
rootCommand.Subcommands.Add(ProcessAllCommand.Create());
rootCommand.Subcommands.Add(FetchLyricsCommand.Create());

var parseResult = rootCommand.Parse(args);
return await parseResult.InvokeAsync();

