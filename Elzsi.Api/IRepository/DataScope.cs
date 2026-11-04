namespace Elzsi.Api.IRepository;

// Who is asking, and which projects they may see. Required by every scoped read.
public sealed record DataScope(long OrganizationId, long UserId, bool IsAdmin, IQueryable<long> ProjectIds);