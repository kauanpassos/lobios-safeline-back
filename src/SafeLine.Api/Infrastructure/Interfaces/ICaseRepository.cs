using SafeLine.Api.Domain;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface ICaseRepository
{
    Task AddAsync(Case newCase, CancellationToken cancellationToken);
    Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken);
    Task<List<Case>> GetAllAsync(CancellationToken cancellationToken);
    Task UpdateStatusAsync(string id, string newStatus, CancellationToken cancellationToken);
}
