using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class NumberSequenceService : INumberSequenceService
{
    private readonly ISequenceRepository _repo;

    public NumberSequenceService(ISequenceRepository repo) => _repo = repo;

    public async Task<long> NextAsync(long organizationId, string key, CancellationToken ct)
    {
        // If two people ask at the same moment, the database refuses one of them
        // (row version or duplicate key). That one simply asks again.
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var seq = await _repo.GetAsync(organizationId, key, ct);

            if (seq is null)
            {
                seq = new DocumentSequence { OrganizationId = organizationId, SequenceKey = key, NextValue = 1 };
                _repo.Add(seq);
            }
            else
            {
                seq.NextValue++;
            }

            try
            {
                await _repo.SaveAsync(ct);
                return seq.NextValue;
            }
            catch (DbUpdateConcurrencyException)
            {
                _repo.Detach(seq);
            }
            catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
            {
                _repo.Detach(seq);
            }
        }

        throw new ConflictException("Could not generate the next number. Please try again.");
    }
}