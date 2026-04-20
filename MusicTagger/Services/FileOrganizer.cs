using MusicTagger.Models;

namespace MusicTagger.Services;

public class FileOrganizer(TagService tagService)
{
    public void RenameTrack(string filePath, bool dryRun = false)
    {
        var track = tagService.ReadTags(filePath);
        var newFileName = track.GetFormattedFileName();
        var directory = Path.GetDirectoryName(filePath)!;
        var newPath = Path.Combine(directory, newFileName);

        if (filePath == newPath)
        {
            ConsoleUI.WriteSkip($"No change: {Path.GetFileName(filePath)}");
            return;
        }

        if (File.Exists(newPath))
        {
            ConsoleUI.WriteWarning($"Exists: {newFileName}");
            return;
        }

        if (dryRun)
        {
            ConsoleUI.WriteInfo($"[DRY RUN] {Path.GetFileName(filePath)} → {newFileName}");
        }
        else
        {
            File.Move(filePath, newPath);
            ConsoleUI.WriteRenamed(Path.GetFileName(filePath), newFileName);
        }
    }

    public void RenameTracksInFolder(string folderPath, bool recursive = false, bool dryRun = false)
    {
        var files = tagService.GetAudioFiles(folderPath, recursive).ToList();
        ConsoleUI.WriteInfo($"Processing {files.Count} tracks");

        foreach (var file in files)
        {
            RenameTrack(file, dryRun);
        }
    }

    public void RenameAlbumFolder(string folderPath, bool recursive = false, bool dryRun = false)
    {
        var files = tagService.GetAudioFiles(folderPath, recursive).ToList();
        if (files.Count == 0)
        {
            ConsoleUI.WriteWarning($"No audio files found");
            return;
        }

        var tracks = files.Select(tagService.ReadTags).ToList();
        var album = AlbumInfo.FromTracks(tracks, folderPath);
        var newFolderName = album.GetFormattedFolderName();
        var parentDir = Path.GetDirectoryName(folderPath)!;
        var newPath = Path.Combine(parentDir, newFolderName);

        if (folderPath == newPath)
        {
            ConsoleUI.WriteSkip($"No change: {Path.GetFileName(folderPath)}");
            return;
        }

        if (Directory.Exists(newPath))
        {
            ConsoleUI.WriteWarning($"Exists: {newFolderName}");
            return;
        }

        if (dryRun)
        {
            ConsoleUI.WriteInfo($"[DRY RUN] {Path.GetFileName(folderPath)} → {newFolderName}");
        }
        else
        {
            Directory.Move(folderPath, newPath);
            ConsoleUI.WriteRenamed(Path.GetFileName(folderPath), newFolderName);
        }
    }

    public void FlattenArtistSubfolders(string artistFolder, bool dryRun = false)
    {
        var subfolders = Directory.GetDirectories(artistFolder);

        foreach (var subfolder in subfolders)
        {
            var nestedFolders = Directory.GetDirectories(subfolder);
            foreach (var nested in nestedFolders)
            {
                var targetName = Path.GetFileName(nested);
                var targetPath = Path.Combine(artistFolder, targetName);

                if (Directory.Exists(targetPath))
                {
                    ConsoleUI.WriteWarning($"Exists: {targetName}");
                    continue;
                }

                if (dryRun)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Would move: {Path.GetFileName(nested)}");
                }
                else
                {
                    Directory.Move(nested, targetPath);
                    ConsoleUI.WriteSuccess($"Moved: {Path.GetFileName(nested)}");
                }
            }

            // Remove empty subfolder
            if (!dryRun && !Directory.EnumerateFileSystemEntries(subfolder).Any())
            {
                Directory.Delete(subfolder);
                ConsoleUI.WriteDeleted($"Empty folder: {Path.GetFileName(subfolder)}");
            }
        }
    }

    public void NormalizeAlbumStructure(string folderPath, bool dryRun = false)
    {
        // Ensure all audio files are directly in the album folder
        var audioFiles = tagService.GetAudioFiles(folderPath, recursive: true).ToList();

        foreach (var file in audioFiles)
        {
            var directory = Path.GetDirectoryName(file)!;
            if (directory != folderPath)
            {
                var fileName = Path.GetFileName(file);
                var targetPath = Path.Combine(folderPath, fileName);

                if (File.Exists(targetPath))
                {
                    ConsoleUI.WriteWarning($"Exists: {fileName}");
                    continue;
                }

                if (dryRun)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Would move: {fileName}");
                }
                else
                {
                    File.Move(file, targetPath);
                    ConsoleUI.WriteSuccess($"Moved to root: {fileName}");
                }
            }
        }

        // Remove empty subdirectories
        if (!dryRun)
        {
            RemoveEmptyDirectories(folderPath);
        }
    }

    /// <summary>
    /// Rename disc folders to consistent "Disc N" format
    /// </summary>
    public List<string> RenameDiscFolders(string albumPath, List<(string path, int discNumber)> discFolders, bool dryRun = false)
    {
        var renamedPaths = new List<string>();

        foreach (var (path, discNumber) in discFolders)
        {
            var parentDir = Path.GetDirectoryName(path)!;
            var newFolderName = $"Disc {discNumber}";
            var newPath = Path.Combine(parentDir, newFolderName);

            if (path == newPath)
            {
                ConsoleUI.WriteSkip($"No change: {Path.GetFileName(path)}");
                renamedPaths.Add(path);
                continue;
            }

            if (Directory.Exists(newPath))
            {
                ConsoleUI.WriteWarning($"Exists: {newFolderName}");
                renamedPaths.Add(path); // Keep original path
                continue;
            }

            if (dryRun)
            {
                ConsoleUI.WriteInfo($"[DRY RUN] {Path.GetFileName(path)} -> {newFolderName}");
                renamedPaths.Add(path); // Return original path in dry run
            }
            else
            {
                Directory.Move(path, newPath);
                ConsoleUI.WriteRenamed(Path.GetFileName(path), newFolderName);
                renamedPaths.Add(newPath);
            }
        }

        return renamedPaths;
    }

    private static void RemoveEmptyDirectories(string rootPath)
    {
        foreach (var dir in Directory.GetDirectories(rootPath))
        {
            RemoveEmptyDirectories(dir);
            if (!Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
                ConsoleUI.WriteDeleted($"Empty folder: {Path.GetFileName(dir)}");
            }
        }
    }
}
