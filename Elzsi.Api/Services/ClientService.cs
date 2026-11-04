using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class ClientService : IClientService
{
    private readonly IClientRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public ClientService(IClientRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    public Task<PagedResult<ClientDto>> ListAsync(ClientListQuery q, CancellationToken ct) =>
        _repo.SearchAsync(_user.OrganizationId, q, ct);

    public async Task<ClientDto> GetAsync(long id, CancellationToken ct) =>
        await _repo.GetDtoAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Client not found.");

    public async Task<ClientDto> CreateAsync(SaveClientDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.NameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A client named '{name}' already exists.");

        var client = new Client
        {
            OrganizationId = orgId,
            Name = name,
            Phone = dto.Phone.ToNullIfBlank(),
            Email = dto.Email.ToNullIfBlank(),
            GstNumber = dto.GstNumber.ToNullIfBlank()?.ToUpperInvariant()
        };

        _repo.Add(client);
        await _repo.SaveAsync(ct);   // the unique index is the final guard against duplicates

        _audit.Record("ClientCreated", "Client", client.Id, null, new { client.Name, client.Phone, client.Email, client.GstNumber });
        await _repo.SaveAsync(ct);

        return await GetAsync(client.Id, ct);
    }

    public async Task<ClientDto> UpdateAsync(long id, SaveClientDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var client = await _repo.GetEntityAsync(id, orgId, ct) ?? throw new NotFoundException("Client not found.");

        var name = dto.Name.Trim();
        if (await _repo.NameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A client named '{name}' already exists.");

        var old = new { client.Name, client.Phone, client.Email, client.GstNumber };

        client.Name = name;
        client.Phone = dto.Phone.ToNullIfBlank();
        client.Email = dto.Email.ToNullIfBlank();
        client.GstNumber = dto.GstNumber.ToNullIfBlank()?.ToUpperInvariant();

        _audit.Record("ClientUpdated", "Client", client.Id, old, new { client.Name, client.Phone, client.Email, client.GstNumber });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var client = await _repo.GetEntityAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Client not found.");

        if (client.IsActive == active) return;

        if (!active && await _repo.HasOpenProjectsAsync(id, ct))
            throw new BusinessRuleException("This client still has projects that are not completed.");

        client.IsActive = active;
        _audit.Record(active ? "ClientActivated" : "ClientDeactivated", "Client", client.Id);
        await _repo.SaveAsync(ct);
    }
}