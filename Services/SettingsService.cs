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
