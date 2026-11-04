using Elzsi.Api.Data;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class SequenceRepository : ISequenceRepository
{
    private readonly AppDbContext _db;

    public SequenceRepository(AppDbContext db) => _db = db;

    public Task<DocumentSequence?> GetAsync(long organizationId, string key, CancellationToken ct) =>
        _db.DocumentSequences.FirstOrDefaultAsync(s => s.OrganizationId == organizationId && s.SequenceKey == key, ct);

    public void Add(DocumentSequence sequence) => _db.DocumentSequences.Add(sequence);

    public void Detach(DocumentSequence sequence) => _db.Entry(sequence).State = EntityState.Detached;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}