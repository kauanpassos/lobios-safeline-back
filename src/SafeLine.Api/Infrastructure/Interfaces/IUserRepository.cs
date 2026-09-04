using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task UpsertAsync(User user, CancellationToken cancellationToken = default);
}