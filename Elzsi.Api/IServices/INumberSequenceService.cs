namespace Elzsi.Api.IServices;

public interface INumberSequenceService
{
    // Gives the next number for a key (for example "WRK"). Call it before adding other
    // records to the database context, because it saves straight away.
    Task<long> NextAsync(long organizationId, string key, CancellationToken ct);
}