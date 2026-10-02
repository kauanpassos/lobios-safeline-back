using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface ICaseRepository
{
    Task AddAsync(Case newCase, CancellationToken cancellationToken);
    Task<Case?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken);
    Task<List<Case>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<List<Case>> GetAllAsync(int limit = 50, CancellationToken cancellationToken = default);
    Task UpdateStatusAsync(string id, string previousStatus, string newStatus, string? changedByUserId, CancellationToken cancellationToken);
    Task AssignUserAsync(string caseId, string userId, string assignedByUserId, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
