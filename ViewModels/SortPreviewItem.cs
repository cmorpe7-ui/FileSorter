namespace FileSorter.ViewModels;

public class SortPreviewItem
{
    public string SourcePath { get; set; } = string.Empty;
    public string SourceFileName { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public string DestinationFileName { get; set; } = string.Empty;
    public string FullDestinationPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string SizeFormatted { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public bool IsDuplicate { get; set; }
    public int DuplicateGroupId { get; set; }
    public bool IsOverridden { get; set; }
    public string? OverriddenDestination { get; set; }
    public bool WillBeSkipped { get; set; }
    public string? SkipReason { get; set; }

    public static string FormatSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}
