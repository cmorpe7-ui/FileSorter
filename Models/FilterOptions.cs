using System.Collections.Generic;

namespace FileSorter.Models;

public class FilterOptions
{
    /// <summary>
    /// Extensions to include (whitelist). If empty, all extensions allowed unless blacklisted.
    /// Format: ".jpg", ".png", ".pdf" (with leading dot)
    /// </summary>
    public List<string> ExtensionWhitelist { get; set; } = new();

    /// <summary>
    /// Extensions to exclude (blacklist). Applied after whitelist.
    /// Format: ".tmp", ".log", ".bak" (with leading dot)
    /// </summary>
    public List<string> ExtensionBlacklist { get; set; } = new();

    /// <summary>
    /// Minimum file size in bytes. Files smaller than this are skipped.
    /// </summary>
    public long? MinFileSize { get; set; }

    /// <summary>
    /// Maximum file size in bytes. Files larger than this are skipped.
    /// </summary>
    public long? MaxFileSize { get; set; }

    /// <summary>
    /// Minimum file age in days. Files newer than this are skipped.
    /// Based on LastWriteTime.
    /// </summary>
    public int? MinAgeDays { get; set; }

    /// <summary>
    /// Maximum file age in days. Files older than this are skipped.
    /// Based on LastWriteTime.
    /// </summary>
    public int? MaxAgeDays { get; set; }

    /// <summary>
    /// Folder names to exclude during recursive enumeration (e.g., ".git", "node_modules", "bin", "obj")
    /// </summary>
    public List<string> FolderExclusions { get; set; } = new() { ".git", "node_modules", "bin", "obj", "packages", ".vs", "venv", "__pycache__", ".idea", ".vscode" };

    /// <summary>
    /// Whether to apply folder exclusions
    /// </summary>
    public bool UseFolderExclusions { get; set; } = true;

    public bool IsEmpty =>
        ExtensionWhitelist.Count == 0 &&
        ExtensionBlacklist.Count == 0 &&
        !MinFileSize.HasValue &&
        !MaxFileSize.HasValue &&
        !MinAgeDays.HasValue &&
        !MaxAgeDays.HasValue &&
        (!UseFolderExclusions || FolderExclusions.Count == 0);

    public bool MatchesExtension(string extension)
    {
        var ext = extension.ToLowerInvariant();
        if (!ext.StartsWith("."))
            ext = "." + ext;

        if (ExtensionWhitelist.Count > 0)
        {
            if (!ExtensionWhitelist.Contains(ext))
                return false;
        }

        if (ExtensionBlacklist.Contains(ext))
            return false;

        return true;
    }

    public bool MatchesSize(long size)
    {
        if (MinFileSize.HasValue && size < MinFileSize.Value)
            return false;
        if (MaxFileSize.HasValue && size > MaxFileSize.Value)
            return false;
        return true;
    }

    public bool MatchesAge(System.DateTime lastWriteTime)
    {
        var ageDays = (System.DateTime.Now - lastWriteTime).TotalDays;
        if (MinAgeDays.HasValue && ageDays < MinAgeDays.Value)
            return false;
        if (MaxAgeDays.HasValue && ageDays > MaxAgeDays.Value)
            return false;
        return true;
    }

    public bool IsFolderExcluded(string folderName)
    {
        if (!UseFolderExclusions)
            return false;
        return FolderExclusions.Contains(folderName, StringComparer.OrdinalIgnoreCase);
    }

    public FilterOptions Clone()
    {
        return new FilterOptions
        {
            ExtensionWhitelist = new List<string>(ExtensionWhitelist),
            ExtensionBlacklist = new List<string>(ExtensionBlacklist),
            MinFileSize = MinFileSize,
            MaxFileSize = MaxFileSize,
            MinAgeDays = MinAgeDays,
            MaxAgeDays = MaxAgeDays,
            FolderExclusions = new List<string>(FolderExclusions),
            UseFolderExclusions = UseFolderExclusions
        };
    }
}