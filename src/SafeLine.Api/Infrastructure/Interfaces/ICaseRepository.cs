using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface ICaseRepository
{
    Task AddAsync(Case newCase, CancellationToken cancellationToken);
    Task<Case?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken);
    Task<List<Case>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    Task<List<Case>> GetAllAsync(int limit = 50, CancellationToken cancellationToken = default);
    
    // Atualizado para contemplar histórico de status
    Task UpdateStatusAsync(string id, string previousStatus, string newStatus, string? changedByUserId, CancellationToken cancellationToken);
    
    // Nova transação de atribuição
    Task AssignUserAsync(string caseId, string userId, string assignedByUserId, CancellationToken cancellationToken = default);
    
    Task UpdateAsync(Case caseItem, CancellationToken cancellationToken = default);
}
