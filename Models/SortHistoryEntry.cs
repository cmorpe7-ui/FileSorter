using Newtonsoft.Json;

namespace FileSorter.Models;

public class SortHistoryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string SourceRoot { get; set; } = string.Empty;
    public string DestinationRoot { get; set; } = string.Empty;
    public List<MoveRecord> Moves { get; set; } = new();
}

public class MoveRecord
{
    public string OriginalPath { get; set; } = string.Empty;
    public string MovedPath { get; set; } = string.Empty;
    public bool Success { get; set; } = true;
    public long SizeBytes { get; set; }
}
