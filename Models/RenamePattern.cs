namespace FileSorter.Models;

public enum RenameType
{
    /// <summary>
    /// Date/time pattern: {date:yyyy-MM-dd}, {time:HHmmss}, {datetime:yyyyMMdd_HHmmss}
    /// </summary>
    DateTime,

    /// <summary>
    /// Sequential counter: {counter:000}, {counter:4}
    /// </summary>
    Counter,

    /// <summary>
    /// Original filename: {name}, {ext}, {name.ext}
    /// </summary>
    OriginalName,

    /// <summary>
    /// Regex replacement: {regex:pattern:replacement}
    /// </summary>
    Regex,

    /// <summary>
    /// Case transformation: {case:lower}, {case:upper}, {case:title}
    /// </summary>
    Case,

    /// <summary>
    /// Trim whitespace: {trim}
    /// </summary>
    Trim,

    /// <summary>
    /// Custom format string with multiple placeholders
    /// </summary>
    Custom
}

public class RenamePattern
{
    public string Name { get; set; } = string.Empty;
    public RenameType Type { get; set; } = RenameType.Custom;
    public string Pattern { get; set; } = "{date:yyyy-MM-dd}_{name}{ext}";
    public string RegexPattern { get; set; } = string.Empty;
    public string RegexReplacement { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; } = 0;

    public static RenamePattern CreateDefault() => new()
    {
        Name = "Default",
        Type = RenameType.Custom,
        Pattern = "{date:yyyy-MM-dd}_{name}{ext}",
        Enabled = true
    };

    public static RenamePattern CreateDatePrefix() => new()
    {
        Name = "Date Prefix",
        Type = RenameType.Custom,
        Pattern = "{date:yyyy-MM-dd}_{name}{ext}",
        Enabled = true
    };

    public static RenamePattern CreateSequential() => new()
    {
        Name = "Sequential",
        Type = RenameType.Custom,
        Pattern = "{counter:000}_{name}{ext}",
        Enabled = true
    };

    public static RenamePattern CreateLowercase() => new()
    {
        Name = "Lowercase",
        Type = RenameType.Case,
        Pattern = "{case:lower}",
        Enabled = true
    };
}