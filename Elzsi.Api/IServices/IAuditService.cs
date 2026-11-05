namespace Elzsi.Api.IServices;

public interface IAuditService
{
    // Adds an audit row to the current save. The caller calls SaveChanges.
    void Record(string action, string entityType, long? entityId, object? oldValues = null, object? newValues = null);
}