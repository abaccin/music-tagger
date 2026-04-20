namespace MusicTagger.Services;

public static class ConsoleUI
{
    // Simple ASCII icons that work in all terminals
    public const string IconSuccess = "[OK]";
    public const string IconError = "[ERR]";
    public const string IconWarning = "[!]";
    public const string IconInfo = "[i]";
    public const string IconMusic = "[#]";
    public const string IconFolder = "[D]";
    public const string IconImage = "[IMG]";
    public const string IconTrash = "[DEL]";
    public const string IconSearch = "[?]";
    public const string IconTag = "[TAG]";
    public const string IconRename = "[->]";
    public const string IconSkip = "[SKIP]";
    public const string IconProcess = "[*]";

    public static void WriteHeader(string text, ConsoleColor color = ConsoleColor.Cyan)
    {
        var width = Math.Max(text.Length + 4, 50);
        var border = new string('═', width - 2);
        var padding = width - 4 - text.Length;
        var leftPad = padding / 2;
        var rightPad = padding - leftPad;

        Console.ForegroundColor = color;
        Console.WriteLine($"╔{border}╗");
        Console.WriteLine($"║ {new string(' ', leftPad)}{text}{new string(' ', rightPad)} ║");
        Console.WriteLine($"╚{border}╝");
        Console.ResetColor();
    }

    public static void WriteDryRunBanner()
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("========================================================");
        Console.WriteLine("  [!] DRY RUN - No changes will be made");
        Console.WriteLine("========================================================");
        Console.ResetColor();
        Console.WriteLine();
    }

    public static void WriteAlbumHeader(string albumName)
    {
        var displayName = albumName.Length > 60 ? albumName[..57] + "..." : albumName;

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"=== {IconMusic} {displayName} ===");
        Console.ResetColor();
    }

    public static void WriteStep(int step, string description)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.Write($"  -- ");
        Console.ForegroundColor = ConsoleColor.White;
        Console.WriteLine($"Step {step}: {description}");
        Console.ResetColor();
    }

    public static void WriteSuccess(string message, int indent = 5)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"{new string(' ', indent)}{IconSuccess} {message}");
        Console.ResetColor();
    }

    public static void WriteError(string message, int indent = 5)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"{new string(' ', indent)}{IconError} {message}");
        Console.ResetColor();
    }

    public static void WriteWarning(string message, int indent = 5)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"{new string(' ', indent)}{IconWarning} {message}");
        Console.ResetColor();
    }

    public static void WriteInfo(string message, int indent = 5)
    {
        Console.ForegroundColor = ConsoleColor.Gray;
        Console.WriteLine($"{new string(' ', indent)}{message}");
        Console.ResetColor();
    }

    public static void WriteSkip(string message, int indent = 5)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"{new string(' ', indent)}{IconSkip} {message}");
        Console.ResetColor();
    }

    public static void WriteDeleted(string filename)
    {
        Console.ForegroundColor = ConsoleColor.DarkYellow;
        Console.WriteLine($"     {IconTrash} Deleted: {filename}");
        Console.ResetColor();
    }

    public static void WriteRenamed(string from, string to)
    {
        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.WriteLine($"     {IconRename} {from} -> {to}");
        Console.ResetColor();
    }

    public static void WriteFound(string message)
    {
        Console.ForegroundColor = ConsoleColor.Blue;
        Console.WriteLine($"     {IconSearch} {message}");
        Console.ResetColor();
    }

    public static void WriteTagged(string message)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"     {IconTag} {message}");
        Console.ResetColor();
    }

    public static void WriteImageInfo(string message)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"     {IconImage} {message}");
        Console.ResetColor();
    }

    public static void WriteFolderInfo(string message)
    {
        Console.ForegroundColor = ConsoleColor.Blue;
        Console.WriteLine($"  {IconFolder} {message}");
        Console.ResetColor();
    }

    public static void WriteSummary(int success, int failed)
    {
        Console.WriteLine();
        if (failed == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"========================================================");
            Console.WriteLine($"  {IconSuccess} COMPLETE! {success} album(s) processed successfully");
            Console.WriteLine($"========================================================");
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"========================================================");
            Console.WriteLine($"  {IconWarning} COMPLETE! {success} succeeded, {failed} failed");
            Console.WriteLine($"========================================================");
        }
        Console.ResetColor();
    }

    public static void WriteListItem(string text)
    {
        Console.ForegroundColor = ConsoleColor.White;
        Console.WriteLine($"  - {text}");
        Console.ResetColor();
    }

    public static void WriteFolderType(string folderType)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"{IconFolder} Detected folder type: {folderType}");
        Console.ResetColor();
    }

    public static void WriteAlbumCount(int count)
    {
        Console.ForegroundColor = ConsoleColor.White;
        Console.WriteLine($"\n{IconMusic} Found {count} album(s) to process:\n");
        Console.ResetColor();
    }
}
