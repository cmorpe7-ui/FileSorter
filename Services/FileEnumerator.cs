using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FileSorter.Models;

namespace FileSorter.Services;

public interface IFileEnumerator
{
    IAsyncEnumerable<FileInfo> EnumerateAsync(string source, bool recursive, CancellationToken ct = default);
    Task<int> CountAsync(string source, bool recursive, CancellationToken ct = default);
}

public class FileEnumerator : IFileEnumerator
{
    private static readonly string[] SystemFileNames =
    {
        "desktop.ini", "thumbs.db", "pagefile.sys", "hiberfil.sys", "swapfile.sys"
    };

    public async IAsyncEnumerable<FileInfo> EnumerateAsync(string source, bool recursive,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        // Use Directory.EnumerateFiles which is lazy, but wrap in Task.Run for true async
        var files = await Task.Run(() =>
            Directory.EnumerateFiles(source, "*", option)
                .Select(f => new FileInfo(f))
                .Where(f => !IsSystemFile(f))
                .ToList(), ct);

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            yield return file;
        }
    }

    public async Task<int> CountAsync(string source, bool recursive, CancellationToken ct = default)
    {
        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        return await Task.Run(() =>
            Directory.EnumerateFiles(source, "*", option)
                .Count(f => !IsSystemFile(new FileInfo(f))), ct);
    }

    private static bool IsSystemFile(FileInfo info)
    {
        // Check system filenames
        if (SystemFileNames.Contains(info.Name.ToLowerInvariant()))
            return true;

        // Check hidden/system attributes
        var attrs = info.Attributes;
        if (attrs.HasFlag(FileAttributes.Hidden) || attrs.HasFlag(FileAttributes.System))
            return true;

        return false;
    }
}
