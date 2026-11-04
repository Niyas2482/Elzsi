using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IClientRepository
{
    Task<PagedResult<ClientDto>> SearchAsync(long orgId, ClientListQuery q, CancellationToken ct);
    Task<ClientDto?> GetDtoAsync(long id, long orgId, CancellationToken ct);
    Task<Client?> GetEntityAsync(long id, long orgId, CancellationToken ct);
    Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    Task<bool> HasOpenProjectsAsync(long clientId, CancellationToken ct);
    void Add(Client client);
    Task SaveAsync(CancellationToken ct);
}