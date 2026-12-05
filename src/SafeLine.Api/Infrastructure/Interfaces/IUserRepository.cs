using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> SearchHrUsersAsync(string search, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<User> Users, int TotalCount)> GetUsersPageAsync(
        string? search,
        int page,
        int pageSize,
        bool includeAdministrativeTargets,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserAuthorizationAuditEntry>> GetAuthorizationAuditPageAsync(
        string? affectedUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<User?> ChangeAuthorizationAsync(
        string userId,
        long expectedVersion,
        string assignmentType,
        string assignmentValue,
        bool grant,
        string actorUserId,
        CancellationToken cancellationToken = default);
    Task<bool> RevokeSessionsAsync(
        string userId,
        string actorUserId,
        CancellationToken cancellationToken = default);
    Task UpdateEmailAsync(string userId, string email, CancellationToken cancellationToken = default);
    Task UpsertAsync(User user, CancellationToken cancellationToken = default);
}