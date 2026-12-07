using System.Collections.Generic;
using System.IO;
using FileSorter.Services;

namespace FileSorter.Models;

public class SortProfile
{
    public string Name { get; set; } = string.Empty;
    public string SourceFolder { get; set; } = string.Empty;
    public string DestinationFolder { get; set; } = string.Empty;
    public SortMode SortMode { get; set; } = SortMode.ByType;
    public bool Recursive { get; set; } = true;
    public bool DryRun { get; set; } = true;
    public bool SkipLocked { get; set; } = true;
    public bool CleanEmptyFolders { get; set; } = false;
    public ConflictPolicy ConflictPolicy { get; set; } = ConflictPolicy.Rename;
    public FilterOptions Filters { get; set; } = new();
    public List<SortRule> CustomRules { get; set; } = new();
    public bool SortInPlace { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime LastUsedAt { get; set; } = DateTime.Now;
    public int UseCount { get; set; } = 0;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Name) &&
        !string.IsNullOrWhiteSpace(SourceFolder) &&
        Directory.Exists(SourceFolder) &&
        (SortInPlace || (!string.IsNullOrWhiteSpace(DestinationFolder) && Directory.Exists(DestinationFolder)));
}