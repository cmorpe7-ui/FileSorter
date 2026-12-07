using System.Collections.Generic;
using FileSorter.Services;

namespace FileSorter.Models;

public class UndoHistoryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Description { get; set; } = string.Empty;
    public string SourceRoot { get; set; } = string.Empty;
    public string DestinationRoot { get; set; } = string.Empty;
    public SortMode SortMode { get; set; }
    public List<MoveRecord> Moves { get; set; } = new();
    public int FilesMoved => Moves.Count(m => m.Success);
    public int FilesFailed => Moves.Count(m => !m.Success);
    public long TotalBytesMoved => Moves.Where(m => m.Success).Sum(m => m.SizeBytes);
    public bool CanUndo => Moves.Any(m => m.Success);
    public bool CanRedo { get; set; } = false;

    public string FormattedTimestamp => Timestamp.ToString("yyyy-MM-dd HH:mm:ss");
    public string FilesSummary => $"{FilesMoved} moved, {FilesFailed} failed";
    public string SizeSummary => FormatSize(TotalBytesMoved);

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