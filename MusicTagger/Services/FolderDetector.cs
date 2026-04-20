using System.Text.RegularExpressions;
using MusicTagger.Services;

namespace MusicTagger.Services;

public class FolderDetector(TagService tagService)
{
    // Regex patterns for disc folder detection
    private static readonly Regex DiscFolderPattern = new(
        @"^(?:cd|disc)\s*(\d+)$|" +                    // cd1, cd 1, disc1, disc 1
        @"^\(?\s*(?:cd|disc)\s*(\d+)\s*\)?$|" +        // (cd 1), (disc 1)
        @"^\[?\s*(?:cd|disc)\s*(\d+)\s*\]?$|" +        // [cd 1], [disc 1]
        @"^.*\((?:cd|disc)\s*(\d+)\).*$|" +            // Album Name (Cd 1)
        @"^.*\[(?:cd|disc)\s*(\d+)\].*$",              // Album Name [Disc 1]
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Determines if a folder is an album folder (contains audio files) or an artist folder (contains album subfolders)
    /// </summary>
    public FolderType DetectFolderType(string folderPath)
    {
        // Check if folder has audio files directly
        var hasDirectAudioFiles = tagService.GetAudioFiles(folderPath, recursive: false).Any();

        if (hasDirectAudioFiles)
        {
            return FolderType.Album;
        }

        // Check if this is a multi-disc album (subfolders are disc folders with audio)
        var subfolders = Directory.GetDirectories(folderPath);
        var discFolders = subfolders.Where(s => IsDiscFolder(Path.GetFileName(s))).ToList();
        
        if (discFolders.Count > 0 && discFolders.All(d => tagService.GetAudioFiles(d, recursive: false).Any()))
        {
            // Before declaring MultiDiscAlbum, check if there are also non-disc subfolders
            // with audio files. If so, this is an Artist folder that happens to contain
            // some loose disc folders, not a single multi-disc album.
            var nonDiscSubfolders = subfolders.Except(discFolders);
            var hasNonDiscAudioFolders = nonDiscSubfolders.Any(s =>
                tagService.GetAudioFiles(s, recursive: false).Any());

            if (!hasNonDiscAudioFolders)
            {
                return FolderType.MultiDiscAlbum;
            }
        }

        // Check subfolders for audio files (direct children)
        foreach (var subfolder in subfolders)
        {
            if (tagService.GetAudioFiles(subfolder, recursive: false).Any())
            {
                return FolderType.Artist;
            }
            
            // Check one level deeper (Artist/Category/Album structure)
            foreach (var nested in Directory.GetDirectories(subfolder))
            {
                if (tagService.GetAudioFiles(nested, recursive: false).Any())
                {
                    return FolderType.Artist;
                }
            }
        }

        // No audio files found
        return FolderType.Unknown;
    }

    /// <summary>
    /// Checks if a folder name represents a disc folder (cd1, Disc 1, etc.)
    /// </summary>
    public static bool IsDiscFolder(string folderName)
    {
        return DiscFolderPattern.IsMatch(folderName);
    }

    /// <summary>
    /// Extracts the disc number from a disc folder name
    /// </summary>
    public static int? GetDiscNumber(string folderName)
    {
        var match = DiscFolderPattern.Match(folderName);
        if (!match.Success) return null;

        // Check each capture group for the disc number
        for (int i = 1; i < match.Groups.Count; i++)
        {
            if (match.Groups[i].Success && int.TryParse(match.Groups[i].Value, out var num))
            {
                return num;
            }
        }
        return null;
    }

    /// <summary>
    /// Gets disc subfolders within an album, sorted by disc number
    /// </summary>
    public List<(string path, int discNumber)> GetDiscFolders(string albumPath)
    {
        var subfolders = Directory.GetDirectories(albumPath);
        var discFolders = new List<(string path, int discNumber)>();

        foreach (var folder in subfolders)
        {
            var folderName = Path.GetFileName(folder);
            var discNum = GetDiscNumber(folderName);
            
            if (discNum.HasValue && tagService.GetAudioFiles(folder, recursive: false).Any())
            {
                discFolders.Add((folder, discNum.Value));
            }
        }

        return discFolders.OrderBy(d => d.discNumber).ToList();
    }

    /// <summary>
    /// Gets all album folders within a given path.
    /// If path is an album folder, returns just that folder.
    /// If path is an artist folder, returns all album subfolders.
    /// </summary>
    public IEnumerable<string> GetAlbumFolders(string folderPath)
    {
        var folderType = DetectFolderType(folderPath);

        switch (folderType)
        {
            case FolderType.Album:
            case FolderType.MultiDiscAlbum:
                yield return folderPath;
                break;

            case FolderType.Artist:
                foreach (var subfolder in Directory.GetDirectories(folderPath))
                {
                    // Check if subfolder is an album (has audio files)
                    if (tagService.GetAudioFiles(subfolder, recursive: false).Any())
                    {
                        yield return subfolder;
                    }
                    // Check if subfolder is a multi-disc album
                    else if (DetectFolderType(subfolder) == FolderType.MultiDiscAlbum)
                    {
                        yield return subfolder;
                    }
                    // Check nested folders (e.g., Artist/Category/Album)
                    else
                    {
                        foreach (var nested in Directory.GetDirectories(subfolder))
                        {
                            if (tagService.GetAudioFiles(nested, recursive: false).Any())
                            {
                                yield return nested;
                            }
                            else if (DetectFolderType(nested) == FolderType.MultiDiscAlbum)
                            {
                                yield return nested;
                            }
                        }
                    }
                }
                break;

            case FolderType.Unknown:
            default:
                // Return empty - no albums found
                break;
        }
    }
}

public enum FolderType
{
    Unknown,
    Album,
    Artist,
    MultiDiscAlbum
}
