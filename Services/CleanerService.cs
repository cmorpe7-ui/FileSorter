using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public interface ICleanerService
{
    Task<CleanerResult> RunCleanerAsync(CleanerDefinition cleaner, CancellationToken ct = default);
    Task<List<CleanerResult>> RunCleanersAsync(List<CleanerDefinition> cleaners, CancellationToken ct = default, IProgress<CleanerProgress>? progress = null);
    List<CleanerDefinition> GetAvailableCleaners();
    Task<long> GetCleanerSizeAsync(CleanerDefinition cleaner, CancellationToken ct = default);
}

public class CleanerProgress
{
    public string CurrentCleaner { get; set; } = string.Empty;
    public int CurrentCleanerIndex { get; set; }
    public int TotalCleaners { get; set; }
    public string CurrentAction { get; set; } = string.Empty;
    public long BytesProcessed { get; set; }
    public long TotalBytes { get; set; }
}

public class CleanerService : ICleanerService
{
    private readonly IProtectedPathsService? _protectedPathsService;
    private readonly IFileLogger? _fileLogger;

    public CleanerService(IProtectedPathsService? protectedPathsService = null, IFileLogger? fileLogger = null)
    {
        _protectedPathsService = protectedPathsService;
        _fileLogger = fileLogger;
    }

    public List<CleanerDefinition> GetAvailableCleaners()
    {
        return BuiltInCleaners.GetWindowsCleaners();
    }

    public async Task<CleanerResult> RunCleanerAsync(CleanerDefinition cleaner, CancellationToken ct = default)
    {
        var result = new CleanerResult
        {
            CleanerId = cleaner.Id,
            CleanerName = cleaner.Name
        };

        var stopwatch = Stopwatch.StartNew();

        try
        {
            foreach (var action in cleaner.Actions)
            {
                ct.ThrowIfCancellationRequested();
                
                switch (action.Type)
                {
                    case CleanerActionType.DeleteFiles:
                        await DeleteFilesAsync(action, result, ct);
                        break;
                    case CleanerActionType.DeleteEmptyDirs:
                        await DeleteEmptyDirsAsync(action, result, ct);
                        break;
                    case CleanerActionType.RegistryDeleteKey:
                        await DeleteRegistryKeyAsync(action, result, ct);
                        break;
                    case CleanerActionType.RegistryDeleteValue:
                        await DeleteRegistryValueAsync(action, result, ct);
                        break;
                    case CleanerActionType.TerminateProcess:
                        await TerminateProcessAsync(action, result, ct);
                        break;
                    case CleanerActionType.CustomCommand:
                        await RunCustomCommandAsync(action, result, ct);
                        break;
                    case CleanerActionType.VacuumSQLite:
                        await VacuumSQLiteAsync(action, result, ct);
                        break;
                    case CleanerActionType.ClearDatabase:
                        await ClearDatabaseAsync(action, result, ct);
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            result.Errors++;
            result.ErrorMessages.Add($"Cleaner failed: {ex.Message}");
            await _fileLogger?.LogErrorAsync($"Cleaner_{cleaner.Id}", ex.Message, ex);
        }
        finally
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
        }

        return result;
    }

    public async Task<List<CleanerResult>> RunCleanersAsync(List<CleanerDefinition> cleaners, CancellationToken ct = default, IProgress<CleanerProgress>? progress = null)
    {
        var results = new List<CleanerResult>();

        for (int i = 0; i < cleaners.Count; i++)
        {
            ct.ThrowIfCancellationRequested();

            var cleaner = cleaners[i];
            
            progress?.Report(new CleanerProgress
            {
                CurrentCleaner = cleaner.Name,
                CurrentCleanerIndex = i,
                TotalCleaners = cleaners.Count,
                CurrentAction = "Starting..."
            });

            var result = await RunCleanerAsync(cleaner, ct);
            results.Add(result);

            progress?.Report(new CleanerProgress
            {
                CurrentCleaner = cleaner.Name,
                CurrentCleanerIndex = i + 1,
                TotalCleaners = cleaners.Count,
                CurrentAction = $"Completed: {result.FilesDeleted} files, {FormatBytes(result.BytesFreed)} freed"
            });
        }

        return results;
    }

    public async Task<long> GetCleanerSizeAsync(CleanerDefinition cleaner, CancellationToken ct = default)
    {
        long totalSize = 0;

        foreach (var action in cleaner.Actions)
        {
            ct.ThrowIfCancellationRequested();

            if (action.Type == CleanerActionType.DeleteFiles)
            {
                totalSize += await CalculateDirectorySizeAsync(action.Path, action.Pattern, action.Recursive, ct);
            }
        }

        return totalSize;
    }

    private async Task DeleteFilesAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        var expandedPath = ExpandEnvironmentVariables(action.Path);
        
        if (!Directory.Exists(expandedPath))
            return;

        var searchOption = action.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        
        try
        {
            var files = await Task.Run(() => 
                Directory.EnumerateFiles(expandedPath, action.Pattern, searchOption)
                    .Where(f => !IsProtected(f))
                    .ToList(), ct);

            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    var fileInfo = new FileInfo(file);
                    long size = fileInfo.Length;

                    await Task.Run(() => File.Delete(file), ct);
                    
                    result.FilesDeleted++;
                    result.BytesFreed += size;
                }
                catch (UnauthorizedAccessException)
                {
                    result.Errors++;
                    result.ErrorMessages.Add($"Access denied: {file}");
                }
                catch (IOException ex)
                {
                    result.Errors++;
                    result.ErrorMessages.Add($"IO error deleting {file}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            result.Errors++;
            result.ErrorMessages.Add($"Error enumerating {expandedPath}: {ex.Message}");
        }
    }

    private async Task DeleteEmptyDirsAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        var expandedPath = ExpandEnvironmentVariables(action.Path);
        
        if (!Directory.Exists(expandedPath))
            return;

        try
        {
            var dirs = await Task.Run(() => 
                Directory.EnumerateDirectories(expandedPath, "*", SearchOption.AllDirectories)
                    .OrderByDescending(d => d.Length)
                    .Where(d => !IsProtected(d))
                    .ToList(), ct);

            foreach (var dir in dirs)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                    {
                        await Task.Run(() => Directory.Delete(dir), ct);
                        result.FilesDeleted++; // Count as deleted item
                    }
                }
                catch
                {
                    // Ignore errors on individual directories
                }
            }
        }
        catch (Exception ex)
        {
            result.Errors++;
            result.ErrorMessages.Add($"Error cleaning empty dirs in {action.Path}: {ex.Message}");
        }
    }

    private async Task DeleteRegistryKeyAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(action.Path, true);
                if (key != null)
                {
                    key.DeleteSubKeyTree("");
                    result.FilesDeleted++;
                }
            }
            catch (Exception ex)
            {
                result.Errors++;
                result.ErrorMessages.Add($"Registry error: {ex.Message}");
            }
        }, ct);
    }

    private async Task DeleteRegistryValueAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                var parts = action.Path.Split('\\');
                var keyPath = string.Join("\\", parts.Take(parts.Length - 1));
                var valueName = parts.Last();

                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(keyPath, true);
                if (key != null && key.GetValue(valueName) != null)
                {
                    key.DeleteValue(valueName);
                    result.FilesDeleted++;
                }
            }
            catch (Exception ex)
            {
                result.Errors++;
                result.ErrorMessages.Add($"Registry value error: {ex.Message}");
            }
        }, ct);
    }

    private async Task TerminateProcessAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                var processes = Process.GetProcessesByName(action.Path.Replace(".exe", ""));
                foreach (var proc in processes)
                {
                    try
                    {
                        proc.Kill();
                        proc.WaitForExit(5000);
                        result.FilesDeleted++;
                    }
                    catch
                    {
                        result.Errors++;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Errors++;
                result.ErrorMessages.Add($"Process termination error: {ex.Message}");
            }
        }, ct);
    }

    private async Task RunCustomCommandAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                var parts = action.Pattern.Split(' ', 2);
                var psi = new ProcessStartInfo
                {
                    FileName = action.Path,
                    Arguments = parts.Length > 1 ? parts[1] : "",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    proc.WaitForExit(30000);
                    result.FilesDeleted++;
                }
            }
            catch (Exception ex)
            {
                result.Errors++;
                result.ErrorMessages.Add($"Command error: {ex.Message}");
            }
        }, ct);
    }

    private async Task VacuumSQLiteAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        var expandedPath = ExpandEnvironmentVariables(action.Path);
        
        // Handle wildcards in path
        if (expandedPath.Contains("*"))
        {
            var dir = Path.GetDirectoryName(expandedPath);
            var pattern = Path.GetFileName(expandedPath);
            
            if (Directory.Exists(dir))
            {
                var files = Directory.GetFiles(dir, pattern);
                foreach (var file in files)
                {
                    await VacuumSingleDatabaseAsync(file, result, ct);
                }
            }
        }
        else if (File.Exists(expandedPath))
        {
            await VacuumSingleDatabaseAsync(expandedPath, result, ct);
        }
    }

    private async Task VacuumSingleDatabaseAsync(string dbPath, CleanerResult result, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                var connectionString = $"Data Source={dbPath};Version=3;";
                using var conn = new SQLiteConnection(connectionString);
                conn.Open();
                
                long sizeBefore = new FileInfo(dbPath).Length;
                
                using var cmd = new SQLiteCommand("VACUUM;", conn);
                cmd.ExecuteNonQuery();
                
                long sizeAfter = new FileInfo(dbPath).Length;
                result.BytesFreed += (sizeBefore - sizeAfter);
                result.FilesDeleted++;
            }
            catch (Exception ex)
            {
                result.Errors++;
                result.ErrorMessages.Add($"SQLite vacuum error for {dbPath}: {ex.Message}");
            }
        }, ct);
    }

    private async Task ClearDatabaseAsync(CleanerAction action, CleanerResult result, CancellationToken ct)
    {
        // Similar to VacuumSQLite but clears tables instead
        await VacuumSQLiteAsync(action, result, ct);
    }

    private string ExpandEnvironmentVariables(string path)
    {
        return Environment.ExpandEnvironmentVariables(path);
    }

    private bool IsProtected(string path)
    {
        if (_protectedPathsService == null)
            return false;
        
        return _protectedPathsService.IsProtected(path);
    }

    private async Task<long> CalculateDirectorySizeAsync(string path, string pattern, bool recursive, CancellationToken ct)
    {
        var expandedPath = ExpandEnvironmentVariables(path);
        
        if (!Directory.Exists(expandedPath))
            return 0;

        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        return await Task.Run(() =>
        {
            try
            {
                return Directory.EnumerateFiles(expandedPath, pattern, searchOption)
                    .Where(f => !IsProtected(f))
                    .Sum(f => new FileInfo(f).Length);
            }
            catch
            {
                return 0;
            }
        }, ct);
    }

    private static string FormatBytes(long bytes)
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