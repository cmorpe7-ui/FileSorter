using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public enum SortMode
{
    ByType,
    ByDate,
    BySize,
    ByCustomRules
}

public class SortResult
{
    public string SourcePath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public bool Success { get; set; }
    public bool Skipped { get; set; }
    public string? SkipReason { get; set; }
    public string? Error { get; set; }
    public long SizeBytes { get; set; }
}

public interface ISortEngine
{
    Task<List<SortResult>> PreviewAsync(string source, SortMode mode, bool recursive,
        List<SortRule> customRules, IProgress<int>? progress = null, CancellationToken ct = default);

    Task<(List<SortResult> Results, SortHistoryEntry? History)> SortAsync(
        string source, string destination, SortMode mode, bool recursive, bool dryRun,
        bool skipLocked, bool cleanEmptyFolders, List<SortRule> customRules,
        IProgress<int>? progress = null, CancellationToken ct = default);
}

public class SortEngine : ISortEngine
{
    private readonly IFileEnumerator _fileEnumerator;
    private readonly IDestinationResolver _destinationResolver;
    private readonly IFileMover _fileMover;

    public SortEngine(
        IFileEnumerator? fileEnumerator = null,
        IDestinationResolver? destinationResolver = null,
        IFileMover? fileMover = null)
    {
        _fileEnumerator = fileEnumerator ?? new FileEnumerator();
        _destinationResolver = destinationResolver ?? new DestinationResolver();
        _fileMover = fileMover ?? new FileMover();
    }

    public async Task<List<SortResult>> PreviewAsync(string source, SortMode mode, bool recursive,
        List<SortRule> customRules, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        var results = new List<SortResult>();

        // Count files first for progress
        int totalFiles = await _fileEnumerator.CountAsync(source, recursive, ct);
        int processed = 0;

        await foreach (var file in _fileEnumerator.EnumerateAsync(source, recursive, ct))
        {
            ct.ThrowIfCancellationRequested();

            var relativeDir = _destinationResolver.ResolveDestination(file, mode, customRules);
            string destFileName = file.Name;

            results.Add(new SortResult
            {
                SourcePath = file.FullName,
                DestinationPath = Path.Combine(relativeDir, destFileName),
                SizeBytes = file.Length
            });

            processed++;
            if (totalFiles > 0)
                progress?.Report((processed * 100) / totalFiles);
        }

        return results;
    }

    public async Task<(List<SortResult> Results, SortHistoryEntry? History)> SortAsync(
        string source, string destination, SortMode mode, bool recursive, bool dryRun,
        bool skipLocked, bool cleanEmptyFolders, List<SortRule> customRules,
        IProgress<int>? progress = null, CancellationToken ct = default)
    {
        var results = new List<SortResult>();
        var history = new SortHistoryEntry
        {
            SourceRoot = source,
            DestinationRoot = destination
        };

        // Track directories we create for potential cleanup
        var createdDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Count files first for progress
        int totalFiles = await _fileEnumerator.CountAsync(source, recursive, ct);
        int processed = 0;

        await foreach (var file in _fileEnumerator.EnumerateAsync(source, recursive, ct))
        {
            ct.ThrowIfCancellationRequested();

            var relativeDir = _destinationResolver.ResolveDestination(file, mode, customRules);
            string destDir = Path.Combine(destination, relativeDir);
            string destFileName = file.Name;

            // Track directory for cleanup
            createdDirectories.Add(destDir);

            // Get unique destination if file exists
            string destFile = _destinationResolver.GetUniqueDestination(destDir, destFileName);

            // Move the file
            var moveResult = await _fileMover.MoveAsync(file.FullName, destFile, dryRun, skipLocked, ct);

            if (moveResult.Success)
            {
                history.Moves.Add(new MoveRecord
                {
                    OriginalPath = file.FullName,
                    MovedPath = destFile
                });
            }

            results.Add(new SortResult
            {
                SourcePath = moveResult.SourcePath,
                DestinationPath = moveResult.DestinationPath,
                Success = moveResult.Success,
                Skipped = moveResult.Skipped,
                SkipReason = moveResult.SkipReason,
                Error = moveResult.Error,
                SizeBytes = moveResult.SizeBytes
            });

            processed++;
            if (totalFiles > 0)
                progress?.Report((processed * 100) / totalFiles);
        }

        // Clean up empty directories in source if requested
        if (!dryRun && cleanEmptyFolders && recursive)
        {
            CleanEmptyDirectories(source, createdDirectories);
        }

        if (!dryRun && history.Moves.Count > 0)
        {
            return (results, history);
        }

        return (results, null);
    }

    private void CleanEmptyDirectories(string root, HashSet<string> createdDirectories)
    {
        try
        {
            var dirs = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                .OrderByDescending(d => d.Length) // Deepest first
                .ToList();

            foreach (var dir in dirs)
            {
                try
                {
                    // Skip if it's one of our created destination directories
                    if (createdDirectories.Contains(dir))
                        continue;

                    // Skip if directory has files or subdirectories
                    if (Directory.EnumerateFileSystemEntries(dir).Any())
                        continue;

                    Directory.Delete(dir);
                }
                catch
                {
                    // Ignore errors on individual directories
                }
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}
