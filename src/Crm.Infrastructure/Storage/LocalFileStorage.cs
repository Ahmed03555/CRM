using Crm.Application.Abstractions.Services;
using Microsoft.Extensions.Options;

namespace Crm.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Root folder (a shared volume in Docker so every instance sees the same files).</summary>
    public string RootPath { get; init; } = "storage";

    /// <summary>Public base URL — point it at the CDN (e.g. https://cdn.example.com/files) in production.</summary>
    public string PublicBaseUrl { get; init; } = "/files";
}

/// <summary>
/// Disk-based storage behind <see cref="IFileStorage"/>. Swap for S3/Azure Blob in the cloud
/// without touching any handler. File names are randomised (no overwrite, no path traversal),
/// which also makes URLs immutable → safe to cache for a year on the CDN.
/// </summary>
internal sealed class LocalFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly StorageOptions _options = options.Value;

    public async Task<StoredFile> SaveAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken)
    {
        var safeFolder = string.Join('/', folder.Split('/', StringSplitOptions.RemoveEmptyEntries).Where(p => p != ".." && p != "."));
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var relative = $"{safeFolder}/{Guid.CreateVersion7():N}{extension}";
        var fullPath = FullPath(relative);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using (var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(file, cancellationToken);
        }

        return new StoredFile(relative, $"{_options.PublicBaseUrl.TrimEnd('/')}/{relative}");
    }

    public Task<Stream> OpenReadAsync(string path, CancellationToken cancellationToken) =>
        Task.FromResult<Stream>(new FileStream(FullPath(path), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));

    public Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        File.Delete(FullPath(path));
        return Task.CompletedTask;
    }

    private string FullPath(string relative)
    {
        var root = Path.GetFullPath(_options.RootPath);
        var full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(root, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid storage path.");
        }

        return full;
    }
}
