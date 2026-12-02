using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IMessageRepository
{
    Task AddAsync(CaseMessage message, CancellationToken cancellationToken = default);
    Task<List<CaseMessage>> GetByCaseIdAsync(
        string caseId,
        int? limit = null,
        DateTime? beforeCreatedAt = null,
        string? beforeId = null,
        CancellationToken cancellationToken = default);
}
