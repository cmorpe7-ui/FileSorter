using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IProtectedPathsService
{
    bool IsProtected(string path);
    bool IsProtected(FileInfo file);
    void AddProtectedPath(string path);
    void RemoveProtectedPath(string path);
    IReadOnlyList<string> GetProtectedPaths();
    Task LoadAsync();
    Task SaveAsync();
}

public class ProtectedPathsService : IProtectedPathsService
{
    private readonly string _protectedPathsFile;
    private readonly HashSet<string> _protectedPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ProtectedPathsService(string appDataFolder)
    {
        _protectedPathsFile = Path.Combine(appDataFolder, "protected_paths.json");
        InitializeDefaults();
    }

    private void InitializeDefaults()
    {
        // System-critical paths that should never be touched
        var defaults = new[]
        {
            @"C:\Windows",
            @"C:\Program Files",
            @"C:\Program Files (x86)",
            @"C:\ProgramData",
            @"C:\System Volume Information",
            @"C:\$Recycle.Bin",
            @"C:\Recovery",
            @"C:\Boot",
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Google"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mozilla"),
        };

        foreach (var path in defaults)
        {
            if (Directory.Exists(path))
                _protectedPaths.Add(path);
        }
    }

    public bool IsProtected(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;

        var fullPath = Path.GetFullPath(path).TrimEnd('\\', '/');
        
        foreach (var protectedPath in _protectedPaths)
        {
            var protectedFull = Path.GetFullPath(protectedPath).TrimEnd('\\', '/');
            if (fullPath.StartsWith(protectedFull, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public bool IsProtected(FileInfo file)
    {
        return IsProtected(file.FullName);
    }

    public void AddProtectedPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        var fullPath = Path.GetFullPath(path).TrimEnd('\\', '/');
        _protectedPaths.Add(fullPath);
    }

    public void RemoveProtectedPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        var fullPath = Path.GetFullPath(path).TrimEnd('\\', '/');
        _protectedPaths.Remove(fullPath);
    }

    public IReadOnlyList<string> GetProtectedPaths()
    {
        return _protectedPaths.ToList().AsReadOnly();
    }

    public async Task LoadAsync()
    {
        if (!File.Exists(_protectedPathsFile))
            return;

        try
        {
            var json = await File.ReadAllTextAsync(_protectedPathsFile);
            var paths = JsonSerializer.Deserialize<List<string>>(json, _jsonOptions);
            if (paths != null)
            {
                foreach (var path in paths)
                {
                    if (Directory.Exists(path))
                        _protectedPaths.Add(Path.GetFullPath(path).TrimEnd('\\', '/'));
                }
            }
        }
        catch
        {
            // Ignore load errors, keep defaults
        }
    }

    public async Task SaveAsync()
    {
        try
        {
            var json = JsonSerializer.Serialize(_protectedPaths.ToList(), _jsonOptions);
            await File.WriteAllTextAsync(_protectedPathsFile, json);
        }
        catch
        {
            // Ignore save errors
        }
    }
}