using System.CommandLine;
using MusicTagger.Commands;

var rootCommand = new RootCommand("MusicTagger - Tag, rename, and organize music files");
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

