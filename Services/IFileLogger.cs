using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IFileLogger
{
    Task LogSortStartAsync(string sourceRoot, string destinationRoot, SortMode mode, int fileCount);
    Task LogSortCompleteAsync(string sourceRoot, string destinationRoot, SortMode mode, int filesMoved, int filesSkipped, long totalBytes);
    Task LogErrorAsync(string operation, string message, Exception? ex = null);
    Task LogUndoAsync(string historyId, int movesReverted);
    Task LogProfileActionAsync(string action, string profileName);
}