using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public class FileLogger : IFileLogger
{
    private readonly string _logDirectory;
    private readonly JsonSerializerOptions _jsonOptions;

    public FileLogger()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _logDirectory = Path.Combine(appData, "FileSorter", "logs");
        Directory.CreateDirectory(_logDirectory);

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    private string GetLogFilePath()
    {
        return Path.Combine(_logDirectory, $"sort_{DateTime.Now:yyyyMMdd}.jsonl");
    }

    public async Task LogSortStartAsync(string sourceRoot, string destinationRoot, SortMode mode, int fileCount)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTime.UtcNow,
            Level = "Information",
            Operation = "SortStart",
            Message = $"Started sorting {fileCount} files",
            SourceRoot = sourceRoot,
            DestinationRoot = destinationRoot,
            SortMode = mode.ToString(),
            FileCount = fileCount
        };
        await WriteEntryAsync(entry);
    }

    public async Task LogSortCompleteAsync(string sourceRoot, string destinationRoot, SortMode mode, int filesMoved, int filesSkipped, long totalBytes)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTime.UtcNow,
            Level = "Information",
            Operation = "SortComplete",
            Message = $"Completed: {filesMoved} moved, {filesSkipped} skipped, {FormatSize(totalBytes)}",
            SourceRoot = sourceRoot,
            DestinationRoot = destinationRoot,
            SortMode = mode.ToString(),
            FilesMoved = filesMoved,
            FilesSkipped = filesSkipped,
            TotalBytes = totalBytes
        };
        await WriteEntryAsync(entry);
    }

    public async Task LogErrorAsync(string operation, string message, Exception? ex = null)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTime.UtcNow,
            Level = "Error",
            Operation = operation,
            Message = message,
            Exception = ex?.ToString()
        };
        await WriteEntryAsync(entry);
    }

    public async Task LogUndoAsync(string historyId, int movesReverted)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTime.UtcNow,
            Level = "Information",
            Operation = "Undo",
            Message = $"Undid {movesReverted} moves",
            HistoryId = historyId,
            MovesReverted = movesReverted
        };
        await WriteEntryAsync(entry);
    }

    public async Task LogProfileActionAsync(string action, string profileName)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTime.UtcNow,
            Level = "Information",
            Operation = "Profile",
            Message = $"Profile {action}: {profileName}",
            ProfileName = profileName
        };
        await WriteEntryAsync(entry);
    }

    private async Task WriteEntryAsync(LogEntry entry)
    {
        try
        {
            string json = JsonSerializer.Serialize(entry, _jsonOptions);
            string filePath = GetLogFilePath();
            await File.AppendAllTextAsync(filePath, json + Environment.NewLine);
        }
        catch
        {
            // Ignore logging errors
        }
    }

    private static string FormatSize(long bytes)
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

    private class LogEntry
    {
        public DateTime Timestamp { get; set; }
        public string Level { get; set; } = string.Empty;
        public string Operation { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? SourceRoot { get; set; }
        public string? DestinationRoot { get; set; }
        public string? SortMode { get; set; }
        public int FileCount { get; set; }
        public int FilesMoved { get; set; }
        public int FilesSkipped { get; set; }
        public long TotalBytes { get; set; }
        public string? Exception { get; set; }
        public string? HistoryId { get; set; }
        public int MovesReverted { get; set; }
        public string? ProfileName { get; set; }
    }
}