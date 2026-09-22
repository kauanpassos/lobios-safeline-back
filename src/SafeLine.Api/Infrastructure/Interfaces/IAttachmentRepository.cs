using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IAttachmentRepository
{
    Task AddAsync(Attachment attachment, CancellationToken cancellationToken = default);
    
    Task<List<Attachment>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default);
    
    Task<Attachment?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
