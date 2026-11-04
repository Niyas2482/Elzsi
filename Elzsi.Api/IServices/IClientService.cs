using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.DTOs.Common;

namespace Elzsi.Api.IServices;

public interface IClientService
{
    Task<PagedResult<ClientDto>> ListAsync(ClientListQuery q, CancellationToken ct);
    Task<ClientDto> GetAsync(long id, CancellationToken ct);
    Task<ClientDto> CreateAsync(SaveClientDto dto, CancellationToken ct);
    Task<ClientDto> UpdateAsync(long id, SaveClientDto dto, CancellationToken ct);
    Task SetActiveAsync(long id, bool active, CancellationToken ct);
}