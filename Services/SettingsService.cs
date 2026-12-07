using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FileSorter.Models;

namespace FileSorter.Services;

public class AppSettings
{
    public string LastSourceFolder { get; set; } = string.Empty;
    public string LastDestinationFolder { get; set; } = string.Empty;
    public SortMode SortMode { get; set; } = SortMode.ByType;
    public bool Recursive { get; set; } = true;
    public bool DryRunDefault { get; set; } = true;
    public bool SkipLocked { get; set; } = true;
    public bool CleanEmptyFolders { get; set; } = false;
    public bool DarkMode { get; set; } = true;

    // New fields
    public ConflictPolicy ConflictPolicy { get; set; } = ConflictPolicy.Rename;
    public FilterOptions Filters { get; set; } = new();
    public List<SortProfile> Profiles { get; set; } = new();
    public WatchConfig WatchConfig { get; set; } = new();
    public List<SchedulerConfig> Schedules { get; set; } = new();
    public bool SortInPlace { get; set; } = false;
    public int MaxUndoHistory { get; set; } = 50;
    public WindowState WindowState { get; set; } = new();
    public WipeMethod WipeMethod { get; set; } = WipeMethod.None;
    public RecycleBinMode RecycleBinMode { get; set; } = RecycleBinMode.PermanentDelete;
    public bool UseProtectedPaths { get; set; } = true;
}

public interface ISettingsService
{
    AppSettings Load();
    void Save(AppSettings settings);
}

public class SettingsService : ISettingsService
{
    private readonly string _settingsPath;

    public SettingsService(string settingsPath)
    {
        _settingsPath = settingsPath;
    }

    public AppSettings Load()
    {
        if (!File.Exists(_settingsPath))
            return new AppSettings();

        try
        {
            var json = File.ReadAllText(_settingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return settings ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var dir = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_settingsPath, json);
    }
}
