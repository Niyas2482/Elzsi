namespace Elzsi.Api.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    protected AppException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }
}

public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = "Authentication failed.")
        : base(401, "unauthorized", message) { }
}

public class ForbiddenException : AppException
{
    public ForbiddenException(string message = "You do not have permission to do this.")
        : base(403, "forbidden", message) { }
}

public class NotFoundException : AppException
{
    public NotFoundException(string message = "Resource not found.")
        : base(404, "not_found", message) { }
}

public class ConflictException : AppException
{
    public ConflictException(string message) : base(409, "conflict", message) { }
}

public class BusinessRuleException : AppException
{
    public BusinessRuleException(string message) : base(422, "business_rule", message) { }
}

// Many rows failed at once, for example a bulk attendance save. Each key looks like "Entries[2].WorkerId".
public class RowErrorsException : AppException
{
    public Dictionary<string, string[]> Errors { get; }

    public RowErrorsException(Dictionary<string, string[]> errors)
        : base(400, "validation_failed", "One or more rows have problems.") => Errors = errors;
}