using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public class ProfileService
{
    private readonly string _profilesPath;
    private readonly JsonSerializerOptions _jsonOptions;
    private List<SortProfile> _profiles;

    public ProfileService(string appDataFolder)
    {
        _profilesPath = Path.Combine(appDataFolder, "profiles.json");
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        _profiles = LoadProfiles();
    }

    public IReadOnlyList<SortProfile> Profiles => _profiles;

    public async Task<SortProfile?> GetProfileAsync(string name)
    {
        return _profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public async Task AddProfileAsync(SortProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Name))
            throw new ArgumentException("Profile name cannot be empty");

        profile.CreatedAt = DateTime.Now;
        profile.LastUsedAt = DateTime.Now;
        _profiles.RemoveAll(p => p.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
        _profiles.Add(profile);
        await SaveProfilesAsync();
    }

    public async Task UpdateProfileAsync(SortProfile profile)
    {
        var existing = _profiles.FirstOrDefault(p => p.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            existing.SourceFolder = profile.SourceFolder;
            existing.DestinationFolder = profile.DestinationFolder;
            existing.SortMode = profile.SortMode;
            existing.Recursive = profile.Recursive;
            existing.DryRun = profile.DryRun;
            existing.SkipLocked = profile.SkipLocked;
            existing.CleanEmptyFolders = profile.CleanEmptyFolders;
            existing.ConflictPolicy = profile.ConflictPolicy;
            existing.Filters = profile.Filters;
            existing.CustomRules = profile.CustomRules;
            existing.SortInPlace = profile.SortInPlace;
            existing.LastUsedAt = DateTime.Now;
            existing.UseCount++;
            await SaveProfilesAsync();
        }
    }

    public async Task DeleteProfileAsync(string name)
    {
        _profiles.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        await SaveProfilesAsync();
    }

    public async Task RecordProfileUseAsync(string name)
    {
        var profile = _profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (profile != null)
        {
            profile.LastUsedAt = DateTime.Now;
            profile.UseCount++;
            await SaveProfilesAsync();
        }
    }

    private List<SortProfile> LoadProfiles()
    {
        if (!File.Exists(_profilesPath))
            return new List<SortProfile>();

        try
        {
            var json = File.ReadAllText(_profilesPath);
            var profiles = JsonSerializer.Deserialize<List<SortProfile>>(json, _jsonOptions);
            return profiles ?? new List<SortProfile>();
        }
        catch
        {
            return new List<SortProfile>();
        }
    }

    private async Task SaveProfilesAsync()
    {
        try
        {
            var json = JsonSerializer.Serialize(_profiles, _jsonOptions);
            await File.WriteAllTextAsync(_profilesPath, json);
        }
        catch
        {
            // Ignore save errors
        }
    }
}