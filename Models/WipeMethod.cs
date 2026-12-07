namespace FileSorter.Models;

public enum WipeMethod
{
    /// <summary>
    /// No secure wiping - just delete/move normally
    /// </summary>
    None,

    /// <summary>
    /// Single pass zero-fill
    /// </summary>
    ZeroFill,

    /// <summary>
    /// DoD 5220.22-M (3 passes: zero, random, verify)
    /// </summary>
    DoD,

    /// <summary>
    /// Gutmann method (35 passes)
    /// </summary>
    Gutmann,

    /// <summary>
    /// NIST SP 800-88 (single pass, verified)
    /// </summary>
    Nist
}

public enum RecycleBinMode
{
    /// <summary>
    /// Delete permanently (default behavior)
    /// </summary>
    PermanentDelete,

    /// <summary>
    /// Move to Recycle Bin
    /// </summary>
    RecycleBin
}