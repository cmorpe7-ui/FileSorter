using System.Collections.Generic;

namespace FileSorter.Models;

public class CleanerDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public bool RequiresAdmin { get; set; } = false;
    public List<CleanerAction> Actions { get; set; } = new();
    public List<string> SupportedOS { get; set; } = new() { "Windows" };
}

public class CleanerAction
{
    public CleanerActionType Type { get; set; }
    public string Path { get; set; } = string.Empty;
    public string Pattern { get; set; } = "*";
    public bool Recursive { get; set; } = true;
    public CleanerCondition? Condition { get; set; }
}

public enum CleanerActionType
{
    DeleteFiles,
    DeleteEmptyDirs,
    RegistryDeleteKey,
    RegistryDeleteValue,
    TerminateProcess,
    CustomCommand,
    VacuumSQLite,
    ClearDatabase
}

public class CleanerCondition
{
    public string Type { get; set; } = string.Empty; // age, size, regex, etc.
    public string Value { get; set; } = string.Empty;
}

public class CleanerResult
{
    public string CleanerId { get; set; } = string.Empty;
    public string CleanerName { get; set; } = string.Empty;
    public long BytesFreed { get; set; }
    public int FilesDeleted { get; set; }
    public int Errors { get; set; }
    public List<string> ErrorMessages { get; set; } = new();
    public TimeSpan Duration { get; set; }
}

public static class BuiltInCleaners
{
    public static List<CleanerDefinition> GetWindowsCleaners()
    {
        return new List<CleanerDefinition>
        {
            new CleanerDefinition
            {
                Id = "windows_temp",
                Name = "Windows Temp Files",
                Description = "Temporary files created by Windows and applications",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%TEMP%", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Temp", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Temp", Pattern = "*", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "windows_prefetch",
                Name = "Windows Prefetch",
                Description = "Prefetch files for application launch optimization",
                Category = "System",
                RequiresAdmin = true,
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Prefetch", Pattern = "*.pf", Recursive = false }
                }
            },
            new CleanerDefinition
            {
                Id = "windows_recent",
                Name = "Recent Documents",
                Description = "Recent documents and jump lists",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Microsoft\\Windows\\Recent", Pattern = "*.lnk", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Microsoft\\Windows\\Recent\\AutomaticDestinations", Pattern = "*.automaticDestinations-ms", Recursive = false },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Microsoft\\Windows\\Recent\\CustomDestinations", Pattern = "*.customDestinations-ms", Recursive = false }
                }
            },
            new CleanerDefinition
            {
                Id = "windows_thumbnails",
                Name = "Thumbnail Cache",
                Description = "Cached thumbnails for images and videos",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.TerminateProcess, Path = "explorer.exe" },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer", Pattern = "thumbcache*.db", Recursive = false }
                }
            },
            new CleanerDefinition
            {
                Id = "windows_logs",
                Name = "Windows Logs",
                Description = "Event logs and system logs",
                Category = "System",
                RequiresAdmin = true,
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Logs", Pattern = "*.log", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Logs\\CBS", Pattern = "*.log", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Logs\\DISM", Pattern = "*.log", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "windows_error_reporting",
                Name = "Error Reporting",
                Description = "Windows Error Reporting files and memory dumps",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\CrashDumps", Pattern = "*.dmp", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Minidump", Pattern = "*.dmp", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\MEMORY.DMP", Pattern = "MEMORY.DMP", Recursive = false }
                }
            },
            new CleanerDefinition
            {
                Id = "browser_chrome",
                Name = "Google Chrome",
                Description = "Chrome cache, history, cookies, and temporary files",
                Category = "Browsers",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Cache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Code Cache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\GPUCache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\History" },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Cookies" },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Login Data" },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\Default\\Web Data" }
                }
            },
            new CleanerDefinition
            {
                Id = "browser_edge",
                Name = "Microsoft Edge",
                Description = "Edge cache, history, cookies, and temporary files",
                Category = "Browsers",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\Default\\Cache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\Default\\Code Cache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\Default\\History" },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\Default\\Cookies" }
                }
            },
            new CleanerDefinition
            {
                Id = "browser_firefox",
                Name = "Mozilla Firefox",
                Description = "Firefox cache, history, cookies, and temporary files",
                Category = "Browsers",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Mozilla\\Firefox\\Profiles", Pattern = "*\\cache2\\*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Mozilla\\Firefox\\Profiles", Pattern = "*\\startupCache\\*", Recursive = true },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%APPDATA%\\Mozilla\\Firefox\\Profiles\\*\\places.sqlite" },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%APPDATA%\\Mozilla\\Firefox\\Profiles\\*\\cookies.sqlite" },
                    new() { Type = CleanerActionType.VacuumSQLite, Path = "%APPDATA%\\Mozilla\\Firefox\\Profiles\\*\\formhistory.sqlite" }
                }
            },
            new CleanerDefinition
            {
                Id = "office_temp",
                Name = "Microsoft Office Temp",
                Description = "Temporary files from Microsoft Office applications",
                Category = "Applications",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Microsoft\\Office\\Recent", Pattern = "*.lnk", Recursive = false },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Microsoft\\Office\\UnsavedFiles", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%TEMP%", Pattern = "*.tmp", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "vscode_temp",
                Name = "VS Code",
                Description = "VS Code cache, logs, and temporary files",
                Category = "Applications",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Code\\Cache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Code\\CachedData", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%APPDATA%\\Code\\logs", Pattern = "*.log", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "recycle_bin",
                Name = "Recycle Bin",
                Description = "Empty the Recycle Bin",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.CustomCommand, Path = "PowerShell", Pattern = "-Command \"Clear-RecycleBin -Force -ErrorAction SilentlyContinue\"" }
                }
            },
            new CleanerDefinition
            {
                Id = "memory_dumps",
                Name = "Memory Dumps",
                Description = "System and application crash dumps",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\MEMORY.DMP", Pattern = "MEMORY.DMP", Recursive = false },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\Minidump", Pattern = "*.dmp", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\CrashDumps", Pattern = "*.dmp", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "windows_update_cleanup",
                Name = "Windows Update Cleanup",
                Description = "Remove old Windows update files and superseded components",
                Category = "System",
                RequiresAdmin = true,
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.CustomCommand, Path = "Dism.exe", Pattern = "/Online /Cleanup-Image /StartComponentCleanup /ResetBase" },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\SoftwareDistribution\\Download", Pattern = "*", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "delivery_optimization",
                Name = "Delivery Optimization Files",
                Description = "Files used for Windows Update delivery optimization",
                Category = "System",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%WINDIR%\\SoftwareDistribution\\DeliveryOptimization", Pattern = "*", Recursive = true }
                }
            },
            new CleanerDefinition
            {
                Id = "temporary_internet_files",
                Name = "Temporary Internet Files",
                Description = "Internet Explorer and legacy browser cache",
                Category = "Browsers",
                Actions = new List<CleanerAction>
                {
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Microsoft\\Windows\\INetCache", Pattern = "*", Recursive = true },
                    new() { Type = CleanerActionType.DeleteFiles, Path = "%LOCALAPPDATA%\\Microsoft\\Windows\\INetCookies", Pattern = "*", Recursive = true }
                }
            }
        };
    }
}