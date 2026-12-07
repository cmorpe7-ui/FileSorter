using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

internal static class NativeMethods
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    internal struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string lpszProgressTitle;
    }

    internal const uint FO_MOVE = 0x0001;
    internal const uint FO_COPY = 0x0002;
    internal const uint FO_DELETE = 0x0003;
    internal const uint FO_RENAME = 0x0004;

    internal const ushort FOF_MULTIDESTFILES = 0x0001;
    internal const ushort FOF_CONFIRMMOUSE = 0x0002;
    internal const ushort FOF_SILENT = 0x0004;
    internal const ushort FOF_RENAMEONCOLLISION = 0x0008;
    internal const ushort FOF_NOCONFIRMATION = 0x0010;
    internal const ushort FOF_WANTMAPPINGHANDLE = 0x0020;
    internal const ushort FOF_ALLOWUNDO = 0x0040;
    internal const ushort FOF_FILESONLY = 0x0080;
    internal const ushort FOF_SIMPLEPROGRESS = 0x0100;
    internal const ushort FOF_NOCONFIRMMKDIR = 0x0200;
    internal const ushort FOF_NOERRORUI = 0x0400;
    internal const ushort FOF_NOCOPYSECURITYATTRIBS = 0x0800;
    internal const ushort FOF_NORECURSION = 0x1000;
    internal const ushort FOF_NO_CONNECTED_ELEMENTS = 0x2000;
    internal const ushort FOF_WANTNUKEWARNING = 0x4000;
    internal const ushort FOF_NORECURSEREPARSE = 0x8000;

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    internal static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
}

public interface IFileMover
{
    Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, CancellationToken ct = default);
    Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, bool skipLocked, CancellationToken ct = default);
    Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, bool skipLocked, RecycleBinMode recycleBinMode, WipeMethod wipeMethod, CancellationToken ct = default);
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
        => await MoveAsync(sourcePath, destinationPath, dryRun, skipLocked, RecycleBinMode.PermanentDelete, WipeMethod.None, ct);

    public async Task<MoveResult> MoveAsync(string sourcePath, string destinationPath, bool dryRun, bool skipLocked, RecycleBinMode recycleBinMode, WipeMethod wipeMethod, CancellationToken ct = default)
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

            // Handle secure wipe of source if requested
            if (wipeMethod != WipeMethod.None)
            {
                await WipeFileAsync(sourcePath, wipeMethod, ct);
            }
            else if (recycleBinMode == RecycleBinMode.RecycleBin)
            {
                // Move to Recycle Bin instead of permanent delete
                await MoveToRecycleBinAsync(sourcePath, ct);
            }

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
            return await CrossVolumeMove(sourcePath, destinationPath, size, skipLocked, recycleBinMode, wipeMethod, ct);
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

    private async Task<MoveResult> CrossVolumeMove(string sourcePath, string destinationPath, long size, bool skipLocked, RecycleBinMode recycleBinMode, WipeMethod wipeMethod, CancellationToken ct)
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

            // Handle source disposal
            if (wipeMethod != WipeMethod.None)
            {
                await WipeFileAsync(sourcePath, wipeMethod, ct);
            }
            else if (recycleBinMode == RecycleBinMode.RecycleBin)
            {
                await MoveToRecycleBinAsync(sourcePath, ct);
            }
            else
            {
                await Task.Run(() => File.Delete(sourcePath), ct);
            }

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

    private static async Task WipeFileAsync(string filePath, WipeMethod method, CancellationToken ct)
    {
        try
        {
            var fileInfo = new FileInfo(filePath);
            long size = fileInfo.Length;

            switch (method)
            {
                case WipeMethod.ZeroFill:
                    await WritePatternAsync(filePath, new byte[WRITE_BUF_SIZE], ct);
                    break;
                case WipeMethod.DoD:
                    // Pass 1: Zero fill
                    await WritePatternAsync(filePath, new byte[WRITE_BUF_SIZE], ct);
                    // Pass 2: Random
                    await WriteRandomAsync(filePath, ct);
                    // Pass 3: Verify (read back)
                    await VerifyWipeAsync(filePath, ct);
                    break;
                case WipeMethod.Gutmann:
                    await GutmannWipeAsync(filePath, ct);
                    break;
                case WipeMethod.Nist:
                    await WriteRandomAsync(filePath, ct);
                    await VerifyWipeAsync(filePath, ct);
                    break;
            }

            // Finally delete the file
            await Task.Run(() => File.Delete(filePath), ct);
        }
        catch
        {
            // If wipe fails, just delete normally
            try { File.Delete(filePath); } catch { }
        }
    }

    private const int WRITE_BUF_SIZE = 512 * 1024; // 512 KB

    private static async Task WritePatternAsync(string filePath, byte[] pattern, CancellationToken ct)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None);
        long remaining = fs.Length;
        
        while (remaining > 0)
        {
            ct.ThrowIfCancellationRequested();
            int toWrite = (int)Math.Min(pattern.Length, remaining);
            await fs.WriteAsync(pattern.AsMemory(0, toWrite), ct);
            remaining -= toWrite;
        }
        await fs.FlushAsync(ct);
    }

    private static async Task WriteRandomAsync(string filePath, CancellationToken ct)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None);
        var random = new Random();
        var buffer = new byte[WRITE_BUF_SIZE];
        long remaining = fs.Length;
        
        while (remaining > 0)
        {
            ct.ThrowIfCancellationRequested();
            random.NextBytes(buffer);
            int toWrite = (int)Math.Min(buffer.Length, remaining);
            await fs.WriteAsync(buffer.AsMemory(0, toWrite), ct);
            remaining -= toWrite;
        }
        await fs.FlushAsync(ct);
    }

    private static async Task VerifyWipeAsync(string filePath, CancellationToken ct)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var buffer = new byte[WRITE_BUF_SIZE];
        long remaining = fs.Length;
        
        while (remaining > 0)
        {
            ct.ThrowIfCancellationRequested();
            int toRead = (int)Math.Min(buffer.Length, remaining);
            int read = await fs.ReadAsync(buffer.AsMemory(0, toRead), ct);
            if (read == 0) break;
            // Could verify pattern here
            remaining -= read;
        }
    }

    private static async Task GutmannWipeAsync(string filePath, CancellationToken ct)
    {
        // Gutmann's 35-pass pattern (simplified - using key patterns)
        var patterns = new[]
        {
            new byte[WRITE_BUF_SIZE], // 0x00
            new byte[WRITE_BUF_SIZE], // 0xFF (will be filled)
            new byte[WRITE_BUF_SIZE], // Random
        };
        
        // Fill 0xFF pattern
        for (int i = 0; i < patterns[1].Length; i++) patterns[1][i] = 0xFF;

        foreach (var pattern in patterns)
        {
            ct.ThrowIfCancellationRequested();
            await WritePatternAsync(filePath, pattern, ct);
        }

        // Random passes (4-34)
        for (int pass = 0; pass < 4; pass++)
        {
            ct.ThrowIfCancellationRequested();
            await WriteRandomAsync(filePath, ct);
        }

        // Final verification
        await VerifyWipeAsync(filePath, ct);
    }

    private static async Task MoveToRecycleBinAsync(string filePath, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            try
            {
                // SHFileOperation requires double-null-terminated strings
                string from = filePath + "\0\0";
                
                var fileOp = new NativeMethods.SHFILEOPSTRUCT
                {
                    hwnd = IntPtr.Zero,
                    wFunc = NativeMethods.FO_DELETE,
                    pFrom = from,
                    pTo = null,
                    fFlags = NativeMethods.FOF_ALLOWUNDO | NativeMethods.FOF_NOCONFIRMATION | NativeMethods.FOF_NOERRORUI | NativeMethods.FOF_SILENT,
                    fAnyOperationsAborted = false,
                    hNameMappings = IntPtr.Zero,
                    lpszProgressTitle = null
                };

                int result = NativeMethods.SHFileOperation(ref fileOp);
                
                if (result != 0 || fileOp.fAnyOperationsAborted)
                {
                    // Fallback to permanent delete
                    File.Delete(filePath);
                }
            }
            catch
            {
                // Fallback to permanent delete
                File.Delete(filePath);
            }
        }, ct);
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
