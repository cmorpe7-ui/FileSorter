using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public enum SortMode
{
    ByType,
    ByDate,
    BySize,
    ByCustomRules,
    SortInPlace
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
    public bool IsDuplicate { get; set; }
    public int DuplicateGroupId { get; set; }
}

public interface ISortEngine
{
    Task<List<SortResult>> PreviewAsync(string source, SortMode mode, bool recursive,
        List<SortRule> customRules, ConflictPolicy conflictPolicy, FilterOptions filters,
        bool sortInPlace, IProtectedPathsService? protectedPaths, IProgress<int>? progress = null, CancellationToken ct = default);

    Task<(List<SortResult> Results, SortHistoryEntry? History)> SortAsync(
        string source, string destination, SortMode mode, bool recursive, bool dryRun,
        bool skipLocked, bool cleanEmptyFolders, List<SortRule> customRules,
        ConflictPolicy conflictPolicy, FilterOptions filters, bool sortInPlace,
        IProtectedPathsService? protectedPaths,
        List<string>? emptyFoldersToClean = null,
        IProgress<int>? progress = null, CancellationToken ct = default);
}

public class SortEngine : ISortEngine
{
    private readonly IFileEnumerator _fileEnumerator;
    private readonly IDestinationResolver _destinationResolver;
    private readonly IFileMover _fileMover;
    private readonly IFileLogger _fileLogger;

    public SortEngine(
        IFileEnumerator? fileEnumerator = null,
        IDestinationResolver? destinationResolver = null,
        IFileMover? fileMover = null,
        IFileLogger? fileLogger = null)
    {
        _fileEnumerator = fileEnumerator ?? new FileEnumerator();
        _destinationResolver = destinationResolver ?? new DestinationResolver();
        _fileMover = fileMover ?? new FileMover();
        _fileLogger = fileLogger ?? new FileLogger();
    }

    public async Task<List<SortResult>> PreviewAsync(string source, SortMode mode, bool recursive,
        List<SortRule> customRules, ConflictPolicy conflictPolicy, FilterOptions filters,
        bool sortInPlace, IProtectedPathsService? protectedPaths, IProgress<int>? progress = null, CancellationToken ct = default)
    {
        var results = new List<SortResult>();

        // Count files first for progress
        int totalFiles = await _fileEnumerator.CountAsync(source, recursive, filters, protectedPaths, ct);
        int processed = 0;

        string destinationRoot = sortInPlace ? source : string.Empty;

        // For duplicate detection, group by size first
        var filesBySize = new Dictionary<long, List<FileInfo>>();
        
        await foreach (var file in _fileEnumerator.EnumerateAsync(source, recursive, filters, protectedPaths, ct))
        {
            ct.ThrowIfCancellationRequested();
            
            if (!filesBySize.ContainsKey(file.Length))
                filesBySize[file.Length] = new List<FileInfo>();
            filesBySize[file.Length].Add(file);
        }

        // Now process files and detect duplicates
        var seenHashes = new Dictionary<string, FileInfo>();
        int duplicateGroupCounter = 0;

        foreach (var sizeGroup in filesBySize.Values)
        {
            foreach (var file in sizeGroup)
            {
                ct.ThrowIfCancellationRequested();

                var relativeDir = _destinationResolver.ResolveDestination(file, mode, customRules);
                string destFileName = file.Name;

                string destinationPath;
                if (sortInPlace)
                {
                    destinationPath = Path.Combine(source, relativeDir, destFileName);
                }
                else
                {
                    destinationPath = Path.Combine(relativeDir, destFileName);
                }

                // Check for conflicts in preview
                bool willBeSkipped = false;
                string skipReason = string.Empty;
                bool isDuplicate = false;
                int duplicateGroupId = 0;

                // Check for duplicate by hash (only for same-size files)
                if (sizeGroup.Count > 1)
                {
                    string hash = await ComputeFileHashAsync(file.FullName, ct);
                    if (seenHashes.TryGetValue(hash, out var existingFile))
                    {
                        isDuplicate = true;
                        // Find the group ID for the existing file
                        var existingResult = results.FirstOrDefault(r => r.SourcePath == existingFile.FullName);
                        if (existingResult != null)
                        {
                            duplicateGroupId = existingResult.DuplicateGroupId;
                        }
                        else
                        {
                            duplicateGroupId = ++duplicateGroupCounter;
                        }
                    }
                    else
                    {
                        seenHashes[hash] = file;
                        duplicateGroupId = ++duplicateGroupCounter;
                    }
                }

                var result = new SortResult
                {
                    SourcePath = file.FullName,
                    DestinationPath = destinationPath,
                    SizeBytes = file.Length,
                    Skipped = willBeSkipped,
                    SkipReason = skipReason,
                    IsDuplicate = isDuplicate,
                    DuplicateGroupId = duplicateGroupId
                };

                results.Add(result);

                processed++;
                if (totalFiles > 0)
                    progress?.Report((processed * 100) / totalFiles);
            }
        }

        return results;
    }

    public async Task<(List<SortResult> Results, SortHistoryEntry? History)> SortAsync(
        string source, string destination, SortMode mode, bool recursive, bool dryRun,
        bool skipLocked, bool cleanEmptyFolders, List<SortRule> customRules,
        ConflictPolicy conflictPolicy, FilterOptions filters, bool sortInPlace,
        IProtectedPathsService? protectedPaths,
        List<string>? emptyFoldersToClean = null,
        IProgress<int>? progress = null, CancellationToken ct = default)
    {
        var results = new List<SortResult>();
        var history = new SortHistoryEntry
        {
            SourceRoot = source,
            DestinationRoot = sortInPlace ? source : destination
        };

        // Track directories we create for potential cleanup
        var createdDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Count files first for progress
        int totalFiles = await _fileEnumerator.CountAsync(source, recursive, filters, protectedPaths, ct);
        int processed = 0;

        string destinationRoot = sortInPlace ? source : destination;

        // Log sort start
        if (!dryRun)
        {
            await _fileLogger.LogSortStartAsync(source, destinationRoot, mode, totalFiles);
        }

        try
        {
            await foreach (var file in _fileEnumerator.EnumerateAsync(source, recursive, filters, protectedPaths, ct))
            {
                ct.ThrowIfCancellationRequested();

                var relativeDir = _destinationResolver.ResolveDestination(file, mode, customRules);
                string destDir = Path.Combine(destinationRoot, relativeDir);
                string destFileName = file.Name;

                // Track directory for cleanup
                createdDirectories.Add(destDir);

                // Get unique destination if file exists (with conflict policy)
                string destFile = _destinationResolver.GetUniqueDestination(destDir, destFileName, conflictPolicy, file);

                // Handle skip (empty destination means skip)
                if (string.IsNullOrEmpty(destFile))
                {
                    results.Add(new SortResult
                    {
                        SourcePath = file.FullName,
                        DestinationPath = destDir,
                        SizeBytes = file.Length,
                        Skipped = true,
                        SkipReason = conflictPolicy == ConflictPolicy.HashSkip ? "Duplicate (hash match)" : "Skipped by conflict policy"
                    });
                    processed++;
                    if (totalFiles > 0)
                        progress?.Report((processed * 100) / totalFiles);
                    continue;
                }

                // Move the file
                var moveResult = await _fileMover.MoveAsync(file.FullName, destFile, dryRun, skipLocked, ct);

                if (moveResult.Success)
                {
                    history.Moves.Add(new MoveRecord
                    {
                        OriginalPath = file.FullName,
                        MovedPath = destFile,
                        SizeBytes = moveResult.SizeBytes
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
                CleanEmptyDirectories(source, createdDirectories, emptyFoldersToClean ?? new List<string>());
            }

            if (!dryRun && history.Moves.Count > 0)
            {
                // Log sort complete
                int filesMoved = history.Moves.Count;
                int filesSkipped = results.Count(r => r.Skipped);
                long totalBytes = history.Moves.Sum(m => m.SizeBytes);
                await _fileLogger.LogSortCompleteAsync(source, destinationRoot, mode, filesMoved, filesSkipped, totalBytes);
                return (results, history);
            }

            return (results, null);
        }
        catch (Exception ex)
        {
            await _fileLogger.LogErrorAsync("SortAsync", ex.Message, ex);
            throw;
        }
    }

    private static async Task<string> ComputeFileHashAsync(string filePath, CancellationToken ct)
    {
        try
        {
            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = await sha256.ComputeHashAsync(stream, ct);
            return Convert.ToHexString(hash);
        }
        catch
        {
            return string.Empty;
        }
    }

    private void CleanEmptyDirectories(string root, HashSet<string> createdDirectories, List<string> emptyFoldersToClean)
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

                    // Add to list for preview
                    emptyFoldersToClean.Add(dir);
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
