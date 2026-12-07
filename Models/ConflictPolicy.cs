namespace FileSorter.Models;

public enum ConflictPolicy
{
    /// <summary>
    /// Rename the file by appending a counter: file (1).ext, file (2).ext, etc.
    /// </summary>
    Rename,

    /// <summary>
    /// Skip the file entirely, leave it in the source location.
    /// </summary>
    Skip,

    /// <summary>
    /// Overwrite the existing destination file.
    /// </summary>
    Overwrite,

    /// <summary>
    /// Compare SHA-256 hashes; if identical, skip (treat as duplicate). If different, rename.
    /// </summary>
    HashSkip
}