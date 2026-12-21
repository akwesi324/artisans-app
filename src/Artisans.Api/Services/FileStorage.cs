using Artisans.Api.Configuration;
using Microsoft.Extensions.Options;

namespace Artisans.Api.Services;

/// <summary>
/// Local-disk blob storage split into a public area (work photos) and a private area
/// (ID documents, SR-7). Keys are relative and validated so no request can escape the roots.
/// Swap this implementation for Neon or S3 object storage without touching the controllers.
/// </summary>
public interface IFileStorage
{
    Task<string> SavePublicAsync(string folder, string extension, byte[] bytes, CancellationToken ct = default);
    Task<string> SavePrivateAsync(string folder, string extension, byte[] bytes, CancellationToken ct = default);
    Stream? OpenPublic(string key);
    Stream? OpenPrivate(string key);
    void Delete(string key);
}

public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _publicRoot;
    private readonly string _privateRoot;

    public LocalFileStorage(IOptions<UploadOptions> options, IHostEnvironment env)
    {
        var root = Path.IsPathRooted(options.Value.RootPath)
            ? options.Value.RootPath
            : Path.Combine(env.ContentRootPath, options.Value.RootPath);
        _publicRoot = Path.Combine(root, "public");
        _privateRoot = Path.Combine(root, "private");
        Directory.CreateDirectory(_publicRoot);
        Directory.CreateDirectory(_privateRoot);
    }

    public Task<string> SavePublicAsync(string folder, string extension, byte[] bytes, CancellationToken ct = default)
        => SaveAsync(_publicRoot, folder, extension, bytes, ct);

    public Task<string> SavePrivateAsync(string folder, string extension, byte[] bytes, CancellationToken ct = default)
        => SaveAsync(_privateRoot, folder, extension, bytes, ct);

    public Stream? OpenPublic(string key) => Open(_publicRoot, key);
    public Stream? OpenPrivate(string key) => Open(_privateRoot, key);

    public void Delete(string key)
    {
        foreach (var root in new[] { _publicRoot, _privateRoot })
        {
            var path = Resolve(root, key);
            if (path is not null && File.Exists(path)) File.Delete(path);
        }
    }

    private static async Task<string> SaveAsync(string root, string folder, string extension, byte[] bytes, CancellationToken ct)
    {
        var safeFolder = string.Concat(folder.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
        var ext = extension.StartsWith('.') ? extension : "." + extension;
        var key = $"{safeFolder}/{Guid.NewGuid():N}{ext}";
        var path = Path.Combine(root, safeFolder, Path.GetFileName(key));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, bytes, ct);
        return key;
    }

    private static Stream? Open(string root, string key)
    {
        var path = Resolve(root, key);
        return path is not null && File.Exists(path) ? File.OpenRead(path) : null;
    }

    /// <summary>Resolve a key under root, refusing any path that climbs out of it.</summary>
    private static string? Resolve(string root, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var full = Path.GetFullPath(Path.Combine(root, key.Replace('\\', '/')));
        var rootFull = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        return full.StartsWith(rootFull, StringComparison.Ordinal) ? full : null;
    }
}
