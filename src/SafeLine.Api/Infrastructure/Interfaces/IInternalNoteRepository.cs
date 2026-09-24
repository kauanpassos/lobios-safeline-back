using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IInternalNoteRepository
{
    Task AddAsync(InternalNote note, CancellationToken cancellationToken = default);
    Task<IEnumerable<InternalNote>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default);
}
