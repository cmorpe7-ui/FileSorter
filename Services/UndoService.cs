using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IUndoService
{
    void SaveHistory(SortHistoryEntry entry);
    List<SortHistoryEntry> LoadHistory();
    SortHistoryEntry? GetLast();
    void RemoveLast();
    void UndoLast(string historyPath);
    string HistoryPath { get; }
}

public class UndoService : IUndoService
{
    private readonly string _historyPath;

    public UndoService(string historyPath)
    {
        _historyPath = historyPath;
        HistoryPath = _historyPath;
    }

    public string HistoryPath { get; }

    public void SaveHistory(SortHistoryEntry entry)
    {
        var history = LoadHistory();
        history.Insert(0, entry);

        // Keep last 50 operations
        if (history.Count > 50)
            history.RemoveRange(50, history.Count - 50);

        var dir = Path.GetDirectoryName(_historyPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(history, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_historyPath, json);
    }

    public List<SortHistoryEntry> LoadHistory()
    {
        if (!File.Exists(_historyPath))
            return new List<SortHistoryEntry>();

        try
        {
            var json = File.ReadAllText(_historyPath);
            var history = JsonSerializer.Deserialize<List<SortHistoryEntry>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return history ?? new List<SortHistoryEntry>();
        }
        catch
        {
            return new List<SortHistoryEntry>();
        }
    }

    public SortHistoryEntry? GetLast()
    {
        var history = LoadHistory();
        return history.Count > 0 ? history[0] : null;
    }

    public void RemoveLast()
    {
        var history = LoadHistory();
        if (history.Count > 0)
            history.RemoveAt(0);

        var dir = Path.GetDirectoryName(_historyPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(history, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_historyPath, json);
    }

    public void UndoLast(string historyPath)
    {
        var entry = GetLast();
        if (entry == null || entry.Moves.Count == 0)
            return;

        // Undo in reverse order
        foreach (var move in entry.Moves.AsEnumerable().Reverse())
        {
            try
            {
                if (File.Exists(move.MovedPath))
                {
                    string destDir = Path.GetDirectoryName(move.OriginalPath)!;
                    if (!Directory.Exists(destDir))
                        Directory.CreateDirectory(destDir);

                    string finalPath = move.OriginalPath;
                    if (File.Exists(finalPath))
                    {
                        string name = Path.GetFileNameWithoutExtension(finalPath);
                        string ext = Path.GetExtension(finalPath);
                        int counter = 1;
                        do
                        {
                            finalPath = Path.Combine(destDir, $"{name} (restored {counter}){ext}");
                            counter++;
                        } while (File.Exists(finalPath));
                    }

                    File.Move(move.MovedPath, finalPath);
                }
            }
            catch
            {
                // Skip files that can't be restored
            }
        }

        RemoveLast();
    }
}
