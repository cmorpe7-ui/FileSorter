using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IFileMover
{
    Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, CancellationToken ct = default);
    Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, bool skipLocked, CancellationToken ct = default);
}

public class MoveResult
{
    public string SourcePath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public bool Success { get; set; }
    public bool Skipped { get; set; }
    public string? SkipReason { get; set; }
    public string? Error { get; set; }
    public long SizeBytes { get; set; }
}

public class FileMover : IFileMover
{
    public async Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, CancellationToken ct = default)
        => await MoveAsync(sourcePath, destinationPath, dryRun, true, ct);

    public async Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, bool skipLocked, CancellationToken ct = default)
    {
        var info = new FileInfo(sourcePath);
        long size = info.Length;

        if (dryRun)
        {
            return new MoveResult
            {
                SourcePath = sourcePath,
                DestinationPath = destinationPath,
                Success = true,
                SizeBytes = size
            };
        }

        try
        {
            string destDir = Path.GetDirectoryName(destinationPath)!;
            if (!Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);

            // Try move first (fast, preserves metadata on same volume)
            await Task.Run(() => File.Move(sourcePath, destinationPath), ct);

            return new MoveResult
            {
                SourcePath = sourcePath,
                DestinationPath = destinationPath,
                Success = true,
                SizeBytes = size
            };
        }
        catch (IOException ex) when (IsCrossVolume(ex))
        {
            // Cross-volume move: copy then delete
            return await CrossVolumeMove(sourcePath, destinationPath, size, ct);
        }
        catch (IOException ex) when (skipLocked && IsFileLocked(ex))
        {
            return new MoveResult
            {
                SourcePath = sourcePath,
                Skipped = true,
                SkipReason = "File is locked by another process",
                SizeBytes = size
            };
        }
        catch (UnauthorizedAccessException ex)
        {
            return new MoveResult
            {
                SourcePath = sourcePath,
                Skipped = true,
                SkipReason = "Access denied",
                Error = ex.Message,
                SizeBytes = size
            };
        }
        catch (Exception ex)
        {
            return new MoveResult
            {
                SourcePath = sourcePath,
                Skipped = true,
                SkipReason = "Error",
                Error = ex.Message,
                SizeBytes = size
            };
        }
    }

    private async Task<MoveResult> CrossVolumeMove(string sourcePath, string destinationPath, long size, CancellationToken ct)
    {
        try
        {
            string destDir = Path.GetDirectoryName(destinationPath)!;
            if (!Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);

            // Copy with overwrite
            await Task.Run(() => File.Copy(sourcePath, destinationPath, true), ct);

            // Verify copy with SHA-256
            if (!await VerifyFileHashAsync(sourcePath, destinationPath, ct))
            {
                File.Delete(destinationPath);
                return new MoveResult
                {
                    SourcePath = sourcePath,
                    Skipped = true,
                    SkipReason = "Copy verification failed (hash mismatch)",
                    SizeBytes = size
                };
            }

            // Delete original
            await Task.Run(() => File.Delete(sourcePath), ct);

            return new MoveResult
            {
                SourcePath = sourcePath,
                DestinationPath = destinationPath,
                Success = true,
                SizeBytes = size
            };
        }
        catch (Exception ex)
        {
            // Cleanup on failure
            if (File.Exists(destinationPath))
            {
                try { File.Delete(destinationPath); } catch { }
            }

            return new MoveResult
            {
                SourcePath = sourcePath,
                Skipped = true,
                SkipReason = "Cross-volume move failed",
                Error = ex.Message,
                SizeBytes = size
            };
        }
    }

    private static async Task<bool> VerifyFileHashAsync(string sourcePath, string destPath, CancellationToken ct)
    {
        try
        {
            using var sha256 = SHA256.Create();
            
            byte[] sourceHash;
            using (var sourceStream = File.OpenRead(sourcePath))
            {
                sourceHash = await sha256.ComputeHashAsync(sourceStream, ct);
            }

            byte[] destHash;
            using (var destStream = File.OpenRead(destPath))
            {
                destHash = await sha256.ComputeHashAsync(destStream, ct);
            }

            return sourceHash.SequenceEqual(destHash);
        }
        catch
        {
            // Fallback to size comparison if hash fails
            var sourceInfo = new FileInfo(sourcePath);
            var destInfo = new FileInfo(destPath);
            return sourceInfo.Length == destInfo.Length;
        }
    }

    private static bool IsCrossVolume(IOException ex)
    {
        // ERROR_NOT_SAME_DEVICE = 17 (0x11)
        int errorCode = Marshal.GetHRForException(ex) & 0xFFFF;
        return errorCode == 17;
    }

    private static bool IsFileLocked(IOException exception)
    {
        int errorCode = Marshal.GetHRForException(exception) & 0xFFFF;
        return errorCode is 32 or 33; // ERROR_SHARING_VIOLATION or ERROR_LOCK_VIOLATION
    }
}
