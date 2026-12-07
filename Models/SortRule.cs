using Newtonsoft.Json;

namespace FileSorter.Models;

public class SortRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Pattern { get; set; } = string.Empty;
    public string DestinationFolder { get; set; } = string.Empty;
    public bool IsRegex { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int Priority { get; set; }
    public bool MatchFileName { get; set; } = true;
    public bool MatchExtension { get; set; }
    public string[]? Extensions { get; set; }
}
