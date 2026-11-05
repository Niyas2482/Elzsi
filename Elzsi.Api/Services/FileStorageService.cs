using Elzsi.Api.Configurations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

namespace Elzsi.Api.Services;

public interface IFileStorageService
{
    Task<(string StoredPath, string ContentType)> SaveAsync(IFormFile file, string subFolder, CancellationToken ct);
    Task DeleteAsync(string storedPath);
    (Stream Stream, string ContentType, string FileName) OpenRead(string storedPath, string originalFileName);
    void ValidateFile(IFormFile file);
}

public class FileStorageService : IFileStorageService
{
    private readonly StorageOptions _opts;
    private readonly FileExtensionContentTypeProvider _mime = new();

    public FileStorageService(IOptions<StorageOptions> opts) => _opts = opts.Value;

    public void ValidateFile(IFormFile file)
    {
        if (file == null || file.Length == 0)
            throw new ArgumentException("No file was uploaded.");
        if (file.Length > _opts.MaxFileSizeBytes)
            throw new ArgumentException($"File is too large. Maximum size is {_opts.MaxFileSizeBytes / (1024 * 1024)} MB.");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!_opts.AllowedExtensionSet.Contains(ext))
            throw new ArgumentException($"File type '{ext}' is not allowed.");
    }

    public async Task<(string StoredPath, string ContentType)> SaveAsync(IFormFile file, string subFolder, CancellationToken ct)
    {
        ValidateFile(file);
        var folder = Path.Combine(_opts.RootPath, subFolder);
        Directory.CreateDirectory(folder);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var stored = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, stored);
        var relative = Path.Combine(subFolder, stored);

        await using var stream = File.Create(fullPath);
        await file.CopyToAsync(stream, ct);

        _mime.TryGetContentType(file.FileName, out var ct2);
        return (relative, ct2 ?? "application/octet-stream");
    }

    public Task DeleteAsync(string storedPath)
    {
        var full = Path.Combine(_opts.RootPath, storedPath);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    public (Stream Stream, string ContentType, string FileName) OpenRead(string storedPath, string originalFileName)
    {
        var full = Path.Combine(_opts.RootPath, storedPath);
        if (!File.Exists(full)) throw new FileNotFoundException("The file is no longer on disk.");
        _mime.TryGetContentType(originalFileName, out var ct);
        return (File.OpenRead(full), ct ?? "application/octet-stream", originalFileName);
    }
}