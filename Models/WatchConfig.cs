using System.Collections.Generic;
using System.IO;
using FileSorter.Services;

namespace FileSorter.Models;

public class WatchConfig
{
    public string SourcePath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public SortMode SortMode { get; set; } = SortMode.ByType;
    public bool Recursive { get; set; } = true;
    public ConflictPolicy ConflictPolicy { get; set; } = ConflictPolicy.Rename;
    public FilterOptions Filters { get; set; } = new();
    public List<SortRule> CustomRules { get; set; } = new();
    public bool CleanEmptyFolders { get; set; } = false;
    public bool SortInPlace { get; set; } = false;
    public int DebounceMs { get; set; } = 2000;
    public bool Enabled { get; set; } = false;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartAtLogin { get; set; } = false;
    public DateTime LastStarted { get; set; } = DateTime.MinValue;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(SourcePath) &&
        Directory.Exists(SourcePath) &&
        (SortInPlace || (!string.IsNullOrWhiteSpace(DestinationPath) && Directory.Exists(DestinationPath))) &&
        DebounceMs >= 100;
}