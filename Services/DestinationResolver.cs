using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IDestinationResolver
{
    string ResolveDestination(FileInfo file, SortMode mode, List<SortRule> customRules);
    string GetUniqueDestination(string destinationDir, string fileName);
    string GetUniqueDestination(string destinationDir, string fileName, ConflictPolicy policy, FileInfo sourceFile);
}

public class DestinationResolver : IDestinationResolver
{
    private static readonly string[] ImageExtensions =
    {
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tiff", ".svg", ".ico", ".raw", ".heic"
    };

    private static readonly string[] DocumentExtensions =
    {
        ".pdf", ".doc", ".docx", ".txt", ".rtf", ".odt", ".xls", ".xlsx", ".csv", ".ppt", ".pptx", ".md", ".html", ".htm"
    };

    private static readonly string[] VideoExtensions =
    {
        ".mp4", ".mkv", ".mov", ".avi", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg"
    };

    private static readonly string[] AudioExtensions =
    {
        ".mp3", ".wav", ".flac", ".aac", ".ogg", ".wma", ".m4a", ".opus"
    };

    private static readonly string[] ArchiveExtensions =
    {
        ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso"
    };

    private static readonly string[] ExecutableExtensions =
    {
        ".exe", ".msi", ".bat", ".cmd", ".com", ".ps1", ".vbs", ".dll", ".sys"
    };

    public string ResolveDestination(FileInfo file, SortMode mode, List<SortRule> customRules)
    {
        string ext = file.Extension.ToLowerInvariant();
        string fileName = file.Name.ToLowerInvariant();

        return mode switch
        {
            SortMode.ByType => GetTypeFolder(ext),
            SortMode.ByDate => GetDateFolder(file),
            SortMode.BySize => GetSizeFolder(file.Length),
            SortMode.ByCustomRules => GetCustomRuleFolder(fileName, ext, customRules),
            _ => "Other"
        };
    }

    public string GetUniqueDestination(string destinationDir, string fileName)
    {
        return GetUniqueDestination(destinationDir, fileName, ConflictPolicy.Rename, null!);
    }

    public string GetUniqueDestination(string destinationDir, string fileName, ConflictPolicy policy, FileInfo? sourceFile)
    {
        string fullPath = Path.Combine(destinationDir, fileName);

        if (!File.Exists(fullPath))
            return fullPath;

        switch (policy)
        {
            case ConflictPolicy.Skip:
                // Return empty to indicate skip
                return string.Empty;

            case ConflictPolicy.Overwrite:
                return fullPath;

            case ConflictPolicy.HashSkip:
                if (sourceFile != null && FilesAreIdentical(sourceFile.FullName, fullPath))
                {
                    // Identical file - skip by returning empty
                    return string.Empty;
                }
                // Different file - fall through to rename
                break;

            case ConflictPolicy.Rename:
            default:
                break;
        }

        string name = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);

        int counter = 1;
        string newPath;
        do
        {
            newPath = Path.Combine(destinationDir, $"{name} ({counter}){ext}");
            counter++;
        } while (File.Exists(newPath));

        return newPath;
    }

    private static bool FilesAreIdentical(string file1, string file2)
    {
        try
        {
            var info1 = new FileInfo(file1);
            var info2 = new FileInfo(file2);

            if (info1.Length != info2.Length)
                return false;

            using var sha256 = SHA256.Create();
            byte[] hash1 = sha256.ComputeHash(File.OpenRead(file1));
            byte[] hash2 = sha256.ComputeHash(File.OpenRead(file2));
            return hash1.SequenceEqual(hash2);
        }
        catch
        {
            return false;
        }
    }

    private static string GetTypeFolder(string ext)
    {
        return ext switch
        {
            var e when ImageExtensions.Contains(e) => "Images",
            var e when DocumentExtensions.Contains(e) => "Documents",
            var e when VideoExtensions.Contains(e) => "Videos",
            var e when AudioExtensions.Contains(e) => "Audio",
            var e when ArchiveExtensions.Contains(e) => "Archives",
            var e when ExecutableExtensions.Contains(e) => "Executables",
            _ => "Other"
        };
    }

    private static string GetDateFolder(FileInfo info)
    {
        var date = info.CreationTime;
        if (date == DateTime.MinValue)
            date = info.LastWriteTime;
        return date.ToString("yyyy-MM");
    }

    private static string GetSizeFolder(long bytes)
    {
        return bytes switch
        {
            < 1_048_576 => "Under 1 MB",
            < 10_485_760 => "1-10 MB",
            < 104_857_600 => "10-100 MB",
            _ => "Over 100 MB"
        };
    }

    private static string GetCustomRuleFolder(string fileName, string ext, List<SortRule> customRules)
    {
        var enabledRules = customRules.Where(r => r.IsEnabled).OrderBy(r => r.Priority).ToList();

        foreach (var rule in enabledRules)
        {
            bool match = false;

            if (rule.IsRegex)
            {
                try
                {
                    var input = rule.MatchFileName ? fileName : ext;
                    match = Regex.IsMatch(input, rule.Pattern, RegexOptions.IgnoreCase);
                }
                catch
                {
                    match = false;
                }
            }
            else
            {
                var input = rule.MatchFileName ? fileName : ext;
                match = input.Contains(rule.Pattern.ToLowerInvariant(), StringComparison.OrdinalIgnoreCase);
            }

            if (!match && rule.Extensions?.Length > 0)
            {
                match = rule.Extensions.Contains(ext);
            }

            if (match)
                return rule.DestinationFolder;
        }

        return "Other";
    }
}
