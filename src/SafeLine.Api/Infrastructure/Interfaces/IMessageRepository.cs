using SafeLine.Api.Domain.Models;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IMessageRepository
{
    Task CreateAsync(CaseMessage message, CancellationToken cancellationToken);
    Task<IEnumerable<CaseMessage>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken);
}