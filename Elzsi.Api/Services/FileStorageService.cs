
using Elzsi.Api.Configurations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

namespace Elzsi.Api.Services;

public interface IFileStorageService
{
    Task<(string StoredPath, string ContentType)> SaveAsync(
        IFormFile file, string subFolder, CancellationToken ct);

    Task DeleteAsync(string storedPath);

    (Stream Stream, string ContentType, string FileName) OpenRead(
        string storedPath, string originalFileName);

    void ValidateFile(IFormFile file);
}

public class FileStorageService : IFileStorageService
{
    private readonly StorageOptions _opts;
    private readonly FileExtensionContentTypeProvider _mime = new();

    public FileStorageService(IOptions<StorageOptions> opts)
    {
        _opts = opts.Value;
    }

    public void ValidateFile(IFormFile file)
    {
        if (file == null || file.Length <= 0)
            throw new ArgumentException("No file was uploaded.");

        if (_opts.MaxFileSizeBytes <= 0)
            throw new InvalidOperationException("Maximum file size is not configured correctly.");

        if (file.Length > _opts.MaxFileSizeBytes)
        {
            throw new ArgumentException(
                $"File is too large. Maximum size is {_opts.MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        var safeFileName = GetSafeFileName(file.FileName);
        var ext = Path.GetExtension(safeFileName).ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(ext) ||
            !_opts.AllowedExtensionSet.Contains(ext))
        {
            throw new ArgumentException($"File type '{ext}' is not allowed.");
        }
    }

    public async Task<(string StoredPath, string ContentType)> SaveAsync(
        IFormFile file, string subFolder, CancellationToken ct)
    {
        ValidateFile(file);

        var normalizedFolder = NormalizeRelativePath(subFolder);
        var folder = GetSafeFullPath(normalizedFolder);

        Directory.CreateDirectory(folder);

        var ext = Path.GetExtension(GetSafeFileName(file.FileName))
            .ToLowerInvariant();

        var stored = $"{Guid.NewGuid():N}{ext}";
        var relativePath = $"{normalizedFolder}/{stored}";
        var fullPath = GetSafeFullPath(relativePath);

        try
        {
            await using var stream = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true);

            await file.CopyToAsync(stream, ct);
        }
        catch
        {
            try
            {
                if (File.Exists(fullPath))
                    File.Delete(fullPath);
            }
            catch
            {
                // Preserve the original upload exception.
            }

            throw;
        }

        _mime.TryGetContentType(stored, out var contentType);

        return (
            relativePath,
            contentType ?? "application/octet-stream"
        );
    }

    public Task DeleteAsync(string storedPath)
    {
        var fullPath = GetSafeFullPath(storedPath);

        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    public (Stream Stream, string ContentType, string FileName) OpenRead(
        string storedPath, string originalFileName)
    {
        var fullPath = GetSafeFullPath(storedPath);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The file is no longer on disk.");

        var safeFileName = GetSafeFileName(originalFileName);

        _mime.TryGetContentType(safeFileName, out var contentType);

        return (
            File.OpenRead(fullPath),
            contentType ?? "application/octet-stream",
            safeFileName
        );
    }

    private string GetSafeFullPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            throw new ArgumentException("Storage path cannot be empty.");

        // Reject rooted paths before normalizing separators.
        if (Path.IsPathRooted(relativePath) ||
            relativePath.StartsWith('/') ||
            relativePath.StartsWith('\\') ||
            (relativePath.Length >= 2 &&
             char.IsLetter(relativePath[0]) &&
             relativePath[1] == ':'))
        {
            throw new ArgumentException("Rooted storage paths are not allowed.");
        }

        var normalized = NormalizeRelativePath(relativePath);

        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Storage path cannot be empty.");

        var segments = normalized.Split('/');

        foreach (var segment in segments)
        {
            if (string.IsNullOrWhiteSpace(segment) ||
                segment == "." ||
                segment == ".." ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                segment.Contains(':'))
            {
                throw new ArgumentException("Invalid storage path.");
            }
        }

        var root = Path.GetFullPath(_opts.RootPath);

        var fullPath = Path.GetFullPath(
            Path.Combine(
                root,
                normalized.Replace('/', Path.DirectorySeparatorChar)));

        var rootPrefix = root.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!fullPath.StartsWith(rootPrefix, comparison))
        {
            throw new UnauthorizedAccessException(
                "Access outside the storage directory is not allowed.");
        }

        return fullPath;
    }

    private static string GetSafeFileName(string fileName)
    {
        return Path.GetFileName(fileName.Replace('\\', '/'));
    }

    private static string NormalizeRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Storage path cannot be empty.");

        if (Path.IsPathRooted(path) ||
            path.StartsWith('/') ||
            path.StartsWith('\\') ||
            (path.Length >= 2 &&
             char.IsLetter(path[0]) &&
             path[1] == ':'))
        {
            throw new ArgumentException("Rooted storage paths are not allowed.");
        }

        return path.Replace('\\', '/').Trim('/');
    }
}
