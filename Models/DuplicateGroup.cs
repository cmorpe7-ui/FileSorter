using System.Collections.Generic;
using System.IO;

namespace FileSorter.Models;

public class DuplicateGroup
{
    public string Hash { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public List<DuplicateFile> Files { get; set; } = new();
    public int Count => Files.Count;
    public long TotalSize => FileSize * Count;
    public long WastedSpace => FileSize * (Count - 1);
    public DuplicateFile? RecommendedKeep => Files.OrderByDescending(f => f.LastWriteTime).ThenBy(f => f.FullPath.Length).FirstOrDefault();

    public string SizeFormatted => FormatSize(TotalSize);
    public string WastedSpaceFormatted => FormatSize(WastedSpace);

    private static string FormatSize(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        double size = bytes;
        while (size >= 1024 && i < suffixes.Length - 1)
        {
            size /= 1024;
            i++;
        }
        return $"{size:0.##} {suffixes[i]}";
    }
}

public class DuplicateFile
{
    public string FullPath { get; set; } = string.Empty;
    public string FileName => Path.GetFileName(FullPath);
    public string Directory => Path.GetDirectoryName(FullPath) ?? string.Empty;
    public long Size { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime LastWriteTime { get; set; }
    public DateTime LastAccessTime { get; set; }
    public FileAttributes Attributes { get; set; }
    public bool IsSelectedForDeletion { get; set; } = false;
    public string Hash { get; set; } = string.Empty;
}