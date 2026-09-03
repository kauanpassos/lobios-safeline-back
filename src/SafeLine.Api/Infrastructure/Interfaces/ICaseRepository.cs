using SafeLine.Api.Domain;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface ICaseRepository
{
    Task AddAsync(Case newCase, CancellationToken cancellationToken);
    Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken);
    Task<List<Case>> GetAllAsync(int limit = 50, CancellationToken cancellationToken = default);
    
    Task UpdateStatusAsync(string id, string newStatus, CancellationToken cancellationToken);
}
