using System.Text.RegularExpressions;

namespace MusicTagger.Services;

public class CleanupService
{
    private static readonly string[] JunkFiles =
    [
        "desktop.ini",
        "Thumbs.db",
        ".DS_Store",
        "*.log",
        "*.m3u",
        "*.m3u8",
        "*.pls",
        "*.cue",
        "*.nfo",
        "*.txt",
        "*.url",
        "*.sfv",
        // Synology DiskStation download conflict files
        "*DownloadConflict*"
    ];

    // Image extensions to clean up (all files with these extensions are removed
    // except for protected filenames that serve as album art)
    private static readonly string[] JunkImageExtensions = [".jpg", ".jpeg"];

    private static readonly string[] ProtectedImageFiles =
    [
        "folder.jpg",
        "cover.jpg",
        "album.jpg"
    ];

    // Regex patterns for junk files that can't be matched with simple globs
    private static readonly Regex[] JunkFileRegexes =
    [
        // Browser download conflict files: name[1].ext, name[2].ext, etc.
        new(@"\[\d+\]", RegexOptions.Compiled)
    ];

    private static readonly string[] JunkFolders =
    [
        ".Thumbnails",
        ".thumbnails",
        "@eaDir",
        ".AppleDouble",
        "__MACOSX"
    ];

    public void CleanupFolder(string folderPath, bool recursive = false, bool dryRun = false)
    {
        // Remove junk files
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        foreach (var pattern in JunkFiles)
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(folderPath, pattern, searchOption);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (dryRun)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Would delete: {Path.GetFileName(file)}");
                }
                else
                {
                    try
                    {
                        File.Delete(file);
                        ConsoleUI.WriteDeleted(Path.GetFileName(file));
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error deleting {Path.GetFileName(file)}: {ex.Message}");
                    }
                }
            }
        }

        // Remove files matching regex junk patterns
        foreach (var regex in JunkFileRegexes)
        {
            IEnumerable<string> allFiles;
            try
            {
                allFiles = Directory.EnumerateFiles(folderPath, "*", searchOption);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in allFiles)
            {
                var fileName = Path.GetFileName(file);
                if (!regex.IsMatch(fileName)) continue;

                if (dryRun)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Would delete: {fileName}");
                }
                else
                {
                    try
                    {
                        File.Delete(file);
                        ConsoleUI.WriteDeleted(fileName);
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error deleting {fileName}: {ex.Message}");
                    }
                }
            }
        }

        // Remove non-protected image files
        foreach (var ext in JunkImageExtensions)
        {
            IEnumerable<string> imageFiles;
            try
            {
                imageFiles = Directory.EnumerateFiles(folderPath, "*" + ext, searchOption);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in imageFiles)
            {
                var fileName = Path.GetFileName(file);
                if (ProtectedImageFiles.Contains(fileName, StringComparer.OrdinalIgnoreCase))
                    continue;

                if (dryRun)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Would delete: {fileName}");
                }
                else
                {
                    try
                    {
                        File.Delete(file);
                        ConsoleUI.WriteDeleted(fileName);
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error deleting {fileName}: {ex.Message}");
                    }
                }
            }
        }

        // Remove junk folders
        var directories = recursive
            ? Directory.EnumerateDirectories(folderPath, "*", SearchOption.AllDirectories)
            : Directory.EnumerateDirectories(folderPath);

        foreach (var dir in directories)
        {
            var dirName = Path.GetFileName(dir);
            if (JunkFolders.Contains(dirName, StringComparer.OrdinalIgnoreCase))
            {
                if (dryRun)
                {
                    ConsoleUI.WriteInfo($"[DRY RUN] Would delete folder: {dirName}");
                }
                else
                {
                    try
                    {
                        Directory.Delete(dir, recursive: true);
                        ConsoleUI.WriteDeleted($"Folder: {dirName}");
                    }
                    catch (Exception ex)
                    {
                        ConsoleUI.WriteError($"Error deleting {dirName}: {ex.Message}");
                    }
                }
            }
        }
    }

    public (int files, int folders) CountJunk(string folderPath, bool recursive = false)
    {
        var fileCount = 0;
        var folderCount = 0;
        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        foreach (var pattern in JunkFiles)
        {
            try
            {
                fileCount += Directory.EnumerateFiles(folderPath, pattern, searchOption).Count();
            }
            catch (UnauthorizedAccessException)
            {
                // Skip inaccessible directories
            }
        }

        foreach (var regex in JunkFileRegexes)
        {
            try
            {
                fileCount += Directory.EnumerateFiles(folderPath, "*", searchOption)
                    .Count(f => regex.IsMatch(Path.GetFileName(f)));
            }
            catch (UnauthorizedAccessException)
            {
                // Skip inaccessible directories
            }
        }

        foreach (var ext in JunkImageExtensions)
        {
            try
            {
                fileCount += Directory.EnumerateFiles(folderPath, "*" + ext, searchOption)
                    .Count(f => !ProtectedImageFiles.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase));
            }
            catch (UnauthorizedAccessException)
            {
                // Skip inaccessible directories
            }
        }

        var directories = recursive
            ? Directory.EnumerateDirectories(folderPath, "*", SearchOption.AllDirectories)
            : Directory.EnumerateDirectories(folderPath);

        foreach (var dir in directories)
        {
            var dirName = Path.GetFileName(dir);
            if (JunkFolders.Contains(dirName, StringComparer.OrdinalIgnoreCase))
            {
                folderCount++;
            }
        }

        return (fileCount, folderCount);
    }
}
