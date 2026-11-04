namespace Elzsi.Api.IServices;

public interface ICurrentUser
{
    long UserId { get; }
    long OrganizationId { get; }
    bool IsAdmin { get; }
    string? IpAddress { get; }
}