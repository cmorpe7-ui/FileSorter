using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;
using FileSorter.Services;

namespace FileSorter.Services;

public class CliService
{
    private readonly ISortEngine _sortEngine;
    private readonly IFileLogger _fileLogger;
    private readonly ProfileService _profileService;

    public CliService(ISortEngine sortEngine, IFileLogger fileLogger, ProfileService profileService)
    {
        _sortEngine = sortEngine;
        _fileLogger = fileLogger;
        _profileService = profileService;
    }

    public async Task<int> RunAsync(string[] args, CancellationToken ct = default)
    {
        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
        {
            PrintHelp();
            return 0;
        }

        if (args.Contains("--version") || args.Contains("-v"))
        {
            Console.WriteLine("FileSorter 2.0.0");
            return 0;
        }

        try
        {
            var options = ParseArgs(args);
            
            if (options.ShowHelp)
            {
                PrintHelp();
                return 0;
            }

            if (!string.IsNullOrEmpty(options.ProfileName))
            {
                return await RunProfileAsync(options, ct);
            }

            return await RunDirectAsync(options, ct);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            await _fileLogger.LogErrorAsync("CLI", ex.Message, ex);
            return 1;
        }
    }

    private CliOptions ParseArgs(string[] args)
    {
        var options = new CliOptions();
        
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--source":
                case "-s":
                    options.Source = args[++i];
                    break;
                case "--dest":
                case "-d":
                    options.Destination = args[++i];
                    break;
                case "--mode":
                case "-m":
                    options.Mode = Enum.Parse<SortMode>(args[++i], true);
                    break;
                case "--dry-run":
                    options.DryRun = true;
                    break;
                case "--yes":
                case "-y":
                    options.Confirm = true;
                    break;
                case "--recursive":
                    options.Recursive = true;
                    break;
                case "--no-recursive":
                    options.Recursive = false;
                    break;
                case "--skip-locked":
                    options.SkipLocked = true;
                    break;
                case "--clean-empty":
                    options.CleanEmptyFolders = true;
                    break;
                case "--conflict":
                    options.ConflictPolicy = Enum.Parse<ConflictPolicy>(args[++i], true);
                    break;
                case "--sort-in-place":
                    options.SortInPlace = true;
                    break;
                case "--profile":
                case "-p":
                    options.ProfileName = args[++i];
                    break;
                case "--filter-ext":
                    options.FilterExtensions = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries);
                    break;
                case "--filter-min-size":
                    options.MinFileSize = long.Parse(args[++i]);
                    break;
                case "--filter-max-size":
                    options.MaxFileSize = long.Parse(args[++i]);
                    break;
                case "--filter-min-age":
                    options.MinAgeDays = int.Parse(args[++i]);
                    break;
                case "--filter-max-age":
                    options.MaxAgeDays = int.Parse(args[++i]);
                    break;
                case "--output-json":
                    options.OutputJson = true;
                    break;
                case "--help":
                case "-h":
                    options.ShowHelp = true;
                    break;
            }
        }

        return options;
    }

    private async Task<int> RunProfileAsync(CliOptions options, CancellationToken ct)
    {
        var profile = await _profileService.GetProfileAsync(options.ProfileName);
        if (profile == null)
        {
            Console.Error.WriteLine($"Profile '{options.ProfileName}' not found.");
            return 1;
        }

        await _profileService.RecordProfileUseAsync(profile.Name);

        // Override profile with CLI args
        if (!string.IsNullOrEmpty(options.Source)) profile.SourceFolder = options.Source;
        if (!string.IsNullOrEmpty(options.Destination)) profile.DestinationFolder = options.Destination;
        if (options.Mode.HasValue) profile.SortMode = options.Mode.Value;
        if (options.Recursive.HasValue) profile.Recursive = options.Recursive.Value;
        if (options.DryRun) profile.DryRun = true;
        if (options.Confirm) profile.DryRun = false;
        if (options.SkipLocked.HasValue) profile.SkipLocked = options.SkipLocked.Value;
        if (options.CleanEmptyFolders.HasValue) profile.CleanEmptyFolders = options.CleanEmptyFolders.Value;
        if (options.ConflictPolicy.HasValue) profile.ConflictPolicy = options.ConflictPolicy.Value;
        if (options.SortInPlace) profile.SortInPlace = true;

        if (options.FilterExtensions != null)
            profile.Filters.ExtensionWhitelist = options.FilterExtensions.ToList();
        if (options.MinFileSize.HasValue)
            profile.Filters.MinFileSize = options.MinFileSize.Value;
        if (options.MaxFileSize.HasValue)
            profile.Filters.MaxFileSize = options.MaxFileSize.Value;
        if (options.MinAgeDays.HasValue)
            profile.Filters.MinAgeDays = options.MinAgeDays.Value;
        if (options.MaxAgeDays.HasValue)
            profile.Filters.MaxAgeDays = options.MaxAgeDays.Value;

        return await ExecuteSortAsync(profile, options, ct);
    }

    private async Task<int> RunDirectAsync(CliOptions options, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(options.Source))
        {
            Console.Error.WriteLine("Error: --source is required");
            PrintHelp();
            return 1;
        }

        if (!options.SortInPlace && string.IsNullOrEmpty(options.Destination))
        {
            Console.Error.WriteLine("Error: --dest is required (or use --sort-in-place)");
            return 1;
        }

        if (!Directory.Exists(options.Source))
        {
            Console.Error.WriteLine($"Error: Source directory does not exist: {options.Source}");
            return 1;
        }

        if (!options.SortInPlace && !Directory.Exists(options.Destination))
        {
            Console.Error.WriteLine($"Error: Destination directory does not exist: {options.Destination}");
            return 1;
        }

        var profile = new SortProfile
        {
            Name = "CLI",
            SourceFolder = options.Source,
            DestinationFolder = options.Destination ?? options.Source,
            SortMode = options.Mode ?? SortMode.ByType,
            Recursive = options.Recursive ?? true,
            DryRun = options.DryRun,
            SkipLocked = options.SkipLocked ?? true,
            CleanEmptyFolders = options.CleanEmptyFolders ?? false,
            ConflictPolicy = options.ConflictPolicy ?? ConflictPolicy.Rename,
            SortInPlace = options.SortInPlace,
            Filters = new FilterOptions
            {
                ExtensionWhitelist = options.FilterExtensions?.ToList() ?? new List<string>(),
                MinFileSize = options.MinFileSize,
                MaxFileSize = options.MaxFileSize,
                MinAgeDays = options.MinAgeDays,
                MaxAgeDays = options.MaxAgeDays
            }
        };

        return await ExecuteSortAsync(profile, options, ct);
    }

    private async Task<int> ExecuteSortAsync(SortProfile profile, CliOptions options, CancellationToken ct)
    {
        if (!options.Confirm && !profile.DryRun)
        {
            Console.Write($"This will move files from:\n{profile.SourceFolder}\n\nto:\n{profile.DestinationFolder}\n\nAre you sure? (y/N): ");
            var response = Console.ReadLine();
            if (!response?.Equals("y", StringComparison.OrdinalIgnoreCase) == true)
            {
                Console.WriteLine("Cancelled.");
                return 0;
            }
        }

        var destination = profile.SortInPlace ? profile.SourceFolder : profile.DestinationFolder;

        var (results, history) = await _sortEngine.SortAsync(
            profile.SourceFolder, 
            destination, 
            profile.SortMode, 
            profile.Recursive, 
            profile.DryRun, 
            profile.SkipLocked, 
            profile.CleanEmptyFolders, 
            profile.CustomRules,
            profile.ConflictPolicy,
            profile.Filters,
            profile.SortInPlace,
            null, // protectedPaths
            null, // emptyFoldersToClean
            null, // progress
            ct);

        int filesMoved = results.Count(r => r.Success);
        int filesSkipped = results.Count(r => r.Skipped);
        long totalBytes = results.Where(r => r.Success).Sum(r => r.SizeBytes);

        if (options.OutputJson)
        {
            var summary = new
            {
                source = profile.SourceFolder,
                destination = destination,
                mode = profile.SortMode.ToString(),
                dryRun = profile.DryRun,
                filesMoved,
                filesSkipped,
                totalBytes,
                results = results.Select(r => new
                {
                    source = r.SourcePath,
                    destination = r.DestinationPath,
                    success = r.Success,
                    skipped = r.Skipped,
                    skipReason = r.SkipReason,
                    error = r.Error,
                    sizeBytes = r.SizeBytes
                })
            };
            Console.WriteLine(JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
        }
        else
        {
            Console.WriteLine($"Sort complete: {filesMoved} files moved, {filesSkipped} skipped.");
            if (profile.DryRun)
                Console.WriteLine("(This was a dry-run - no files were actually moved)");
        }

        await _fileLogger.LogSortCompleteAsync(profile.SourceFolder, destination, profile.SortMode, filesMoved, filesSkipped, totalBytes);

        return filesSkipped > 0 && filesMoved == 0 ? 2 : 0;
    }

    private void PrintHelp()
    {
        Console.WriteLine("FileSorter 2.0.0 - Command Line Interface");
        Console.WriteLine();
        Console.WriteLine("Usage: FileSorter [options]");
        Console.WriteLine();
        Console.WriteLine("Required:");
        Console.WriteLine("  --source, -s <path>       Source directory");
        Console.WriteLine("  --dest, -d <path>         Destination directory (not required with --sort-in-place)");
        Console.WriteLine("  --profile, -p <name>      Load a saved profile (overrides other options)");
        Console.WriteLine();
        Console.WriteLine("Sort Options:");
        Console.WriteLine("  --mode, -m <mode>         Sort mode: ByType, ByDate, BySize, ByCustomRules, SortInPlace (default: ByType)");
        Console.WriteLine("  --recursive               Recurse into subdirectories (default: true)");
        Console.WriteLine("  --no-recursive            Do not recurse into subdirectories");
        Console.WriteLine("  --dry-run                 Preview only, don't move files (default: true)");
        Console.WriteLine("  --yes, -y                 Skip confirmation prompt (implies --dry-run=false)");
        Console.WriteLine("  --skip-locked             Skip locked files (default: true)");
        Console.WriteLine("  --clean-empty             Clean empty folders after sort (default: false)");
        Console.WriteLine("  --conflict <policy>       Conflict policy: Rename, Skip, Overwrite, HashSkip (default: Rename)");
        Console.WriteLine("  --sort-in-place           Create subfolders inside source directory");
        Console.WriteLine();
        Console.WriteLine("Filters:");
        Console.WriteLine("  --filter-ext <exts>       Comma-separated extensions to include (e.g. .jpg,.png,.pdf)");
        Console.WriteLine("  --filter-min-size <bytes> Minimum file size in bytes");
        Console.WriteLine("  --filter-max-size <bytes> Maximum file size in bytes");
        Console.WriteLine("  --filter-min-age <days>   Minimum file age in days (based on last write time)");
        Console.WriteLine("  --filter-max-age <days>   Maximum file age in days");
        Console.WriteLine();
        Console.WriteLine("Output:");
        Console.WriteLine("  --output-json             Output results as JSON");
        Console.WriteLine();
        Console.WriteLine("Examples:");
        Console.WriteLine("  FileSorter --source C:\\Downloads --dest C:\\Sorted --mode ByType --yes");
        Console.WriteLine("  FileSorter --source C:\\Photos --dest C:\\Sorted --mode ByDate --filter-ext .jpg,.png --dry-run");
        Console.WriteLine("  FileSorter --profile \"Downloads Tidy\" --yes");
        Console.WriteLine("  FileSorter --source C:\\Data --sort-in-place --mode ByType --yes");
    }

    private class CliOptions
    {
        public string? Source { get; set; }
        public string? Destination { get; set; }
        public SortMode? Mode { get; set; }
        public bool DryRun { get; set; } = true;
        public bool Confirm { get; set; } = false;
        public bool? Recursive { get; set; }
        public bool? SkipLocked { get; set; }
        public bool? CleanEmptyFolders { get; set; }
        public ConflictPolicy? ConflictPolicy { get; set; }
        public bool SortInPlace { get; set; } = false;
        public string? ProfileName { get; set; }
        public string[]? FilterExtensions { get; set; }
        public long? MinFileSize { get; set; }
        public long? MaxFileSize { get; set; }
        public int? MinAgeDays { get; set; }
        public int? MaxAgeDays { get; set; }
        public bool OutputJson { get; set; } = false;
        public bool ShowHelp { get; set; } = false;
    }
}