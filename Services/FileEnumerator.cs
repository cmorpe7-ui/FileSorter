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
    IAsyncEnumerable<FileInfo> EnumerateAsync(string source, bool recursive, FilterOptions? filters = null, IProtectedPathsService? protectedPaths = null, CancellationToken ct = default);
    Task<int> CountAsync(string source, bool recursive, FilterOptions? filters = null, IProtectedPathsService? protectedPaths = null, CancellationToken ct = default);
}

public class FileEnumerator : IFileEnumerator
{
    private static readonly string[] SystemFileNames =
    {
        "desktop.ini", "thumbs.db", "pagefile.sys", "hiberfil.sys", "swapfile.sys"
    };

    public async IAsyncEnumerable<FileInfo> EnumerateAsync(string source, bool recursive, FilterOptions? filters = null, IProtectedPathsService? protectedPaths = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        filters ??= new FilterOptions();

        // Use Directory.EnumerateFiles which is lazy, but wrap in Task.Run for true async
        var files = await Task.Run(() =>
            Directory.EnumerateFiles(source, "*", option)
                .Select(f => new FileInfo(f))
                .Where(f => !IsSystemFile(f))
                .Where(f => filters.MatchesExtension(f.Extension))
                .Where(f => filters.MatchesSize(f.Length))
                .Where(f => filters.MatchesAge(f.LastWriteTime))
                .Where(f => protectedPaths == null || !protectedPaths.IsProtected(f))
                .ToList(), ct);

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            yield return file;
        }
    }

    public async Task<int> CountAsync(string source, bool recursive, FilterOptions? filters = null, IProtectedPathsService? protectedPaths = null, CancellationToken ct = default)
    {
        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        filters ??= new FilterOptions();
        return await Task.Run(() =>
            Directory.EnumerateFiles(source, "*", option)
                .Select(f => new FileInfo(f))
                .Count(f => !IsSystemFile(f) &&
                           filters.MatchesExtension(f.Extension) &&
                           filters.MatchesSize(f.Length) &&
                           filters.MatchesAge(f.LastWriteTime) &&
                           (protectedPaths == null || !protectedPaths.IsProtected(f))), ct);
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
