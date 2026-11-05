namespace Elzsi.Api.IServices;

public interface IPermissionChecker
{
    Task<bool> HasAsync(string permission, CancellationToken ct = default);
}