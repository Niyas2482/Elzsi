namespace Elzsi.Api.Configurations;

public class StorageOptions
{
    public string RootPath { get; set; } = "ElzsiFiles";
    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024; // 20 MB
    public string AllowedExtensions { get; set; } = ".pdf,.doc,.docx,.xls,.xlsx,.jpg,.jpeg,.png,.gif,.webp,.zip,.txt,.csv";

    public IReadOnlySet<string> AllowedExtensionSet =>
        AllowedExtensions.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim().ToLowerInvariant())
            .ToHashSet();
}