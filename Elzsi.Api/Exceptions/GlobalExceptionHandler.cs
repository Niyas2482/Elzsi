using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Exceptions;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        // Row-by-row errors answer like normal validation errors, so the screens handle them the same way.
        if (ex is RowErrorsException rows)
        {
            _logger.LogWarning("Handled validation_failed on {Count} field(s)", rows.Errors.Count);
            var details = new ValidationProblemDetails(rows.Errors)
            {
                Status = 400,
                Title = "One or more validation errors occurred.",
                Instance = ctx.Request.Path
            };
            details.Extensions["code"] = rows.Code;
            details.Extensions["traceId"] = ctx.TraceIdentifier;

            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsJsonAsync(details, (System.Text.Json.JsonSerializerOptions?)null,
                "application/problem+json", ct);
            return true;
        }

        (int status, string code, string title, string detail) = ex switch
        {
            AppException a => (a.StatusCode, a.Code, a.Code.Replace('_', ' '), a.Message),
            DbUpdateConcurrencyException => (409, "concurrency_conflict", "Conflict",
                "This record was changed by someone else. Reload and try again."),
            DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } => (409, "duplicate",
                "Conflict", "A record with the same unique value already exists."),
            _ => (500, "server_error", "Server error", "An unexpected error occurred.")
        };

        if (status >= 500) _logger.LogError(ex, "Unhandled error. TraceId {TraceId}", ctx.TraceIdentifier);
        else _logger.LogWarning("Handled {Code}: {Message}", code, ex.Message);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = ctx.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = ctx.TraceIdentifier;

        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null,
            "application/problem+json", ct);
        return true;
    }
}