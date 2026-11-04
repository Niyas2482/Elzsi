using Elzsi.Api.DTOs.Common;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Helpers;

public static class PagingExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PagedQuery q, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        return new PagedResult<T> { Items = items, Page = q.Page, PageSize = q.PageSize, TotalCount = total };
    }
}