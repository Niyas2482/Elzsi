using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ISequenceRepository
{
    Task<DocumentSequence?> GetAsync(long organizationId, string key, CancellationToken ct);
    void Add(DocumentSequence sequence);
    void Detach(DocumentSequence sequence);
    Task SaveAsync(CancellationToken ct);
}