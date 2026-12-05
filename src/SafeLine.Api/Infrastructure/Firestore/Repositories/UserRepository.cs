using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "users";

    public UserRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var snapshot = await _firestoreDb
            .Collection(CollectionName)
            .Document(id)
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Exists ? snapshot.ConvertTo<User>() : null;
    }

    public async Task<IReadOnlyList<User>> SearchHrUsersAsync(string search, CancellationToken cancellationToken = default)
    {
        var snapshot = await _firestoreDb
            .Collection(CollectionName)
            .GetSnapshotAsync(cancellationToken);

        var normalizedSearch = search.Trim();
        return snapshot.Documents
            .Select(document => document.ConvertTo<User>())
            .Where(user => user.Roles.Contains("HR", StringComparer.Ordinal) ||
                           user.Roles.Contains("HR_ADMIN", StringComparer.Ordinal) ||
                           user.Roles.Contains("ADMIN", StringComparer.Ordinal))
            .Where(user =>
                (user.Name?.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ?? false) ||
                user.Email.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))
            .OrderBy(user => user.Name ?? user.Email, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();
    }

    public async Task<(IReadOnlyList<User> Users, int TotalCount)> GetUsersPageAsync(
        string? search,
        int page,
        int pageSize,
        bool includeAdministrativeTargets,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _firestoreDb.Collection(CollectionName)
            .OrderBy(nameof(User.Email))
            .GetSnapshotAsync(cancellationToken);

        var normalizedSearch = search?.Trim();
        var matchingUsers = snapshot.Documents
            .Select(document => document.ConvertTo<User>())
            .Where(user => includeAdministrativeTargets ||
                           (!user.Roles.Contains("ADMIN", StringComparer.Ordinal) &&
                            !user.Roles.Contains("HR_ADMIN", StringComparer.Ordinal)))
            .Where(user => string.IsNullOrEmpty(normalizedSearch) ||
                           user.Email.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                           (user.Name?.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderBy(user => user.Name ?? user.Email, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return (matchingUsers.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), matchingUsers.Length);
    }

    public async Task<IReadOnlyList<UserAuthorizationAuditEntry>> GetAuthorizationAuditPageAsync(
        string? affectedUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _firestoreDb.Collection("userAuthorizationAudit")
            .OrderByDescending(nameof(UserAuthorizationAuditEntry.OccurredAt))
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(document => document.ConvertTo<UserAuthorizationAuditEntry>())
            .Where(entry => string.IsNullOrEmpty(affectedUserId) || entry.AffectedUserId == affectedUserId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray();
    }

    public async Task<User?> ChangeAuthorizationAsync(
        string userId,
        long expectedVersion,
        string assignmentType,
        string assignmentValue,
        bool grant,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var userReference = _firestoreDb.Collection(CollectionName).Document(userId);
        var auditReference = _firestoreDb.Collection("userAuthorizationAudit").Document();

        await _firestoreDb.RunTransactionAsync(async transaction =>
        {
            var snapshot = await transaction.GetSnapshotAsync(userReference, cancellationToken);
            if (!snapshot.Exists)
            {
                throw new KeyNotFoundException("Usuário não encontrado.");
            }

            var currentUser = snapshot.ConvertTo<User>();
            if (currentUser.AuthorizationVersion != expectedVersion)
            {
                throw new InvalidOperationException("As permissões do usuário foram alteradas em paralelo. Atualize os dados e tente novamente.");
            }

            var assignmentField = assignmentType == "role"
                ? nameof(User.Roles)
                : nameof(User.Permissions);
            var updatedAssignments = ApplicationAuthorization.ChangeAssignment(
                currentUser,
                assignmentType,
                assignmentValue,
                grant);
            transaction.Update(userReference, new Dictionary<string, object>
            {
                [assignmentField] = updatedAssignments,
                [nameof(User.AuthorizationVersion)] = FieldValue.Increment(1)
            });
            transaction.Create(auditReference, new UserAuthorizationAuditEntry
            {
                ActorUserId = actorUserId,
                AffectedUserId = userId,
                Operation = grant ? "GRANT" : "REVOKE",
                AssignmentType = assignmentType,
                AssignmentValue = assignmentValue,
                OccurredAt = DateTime.UtcNow
            });
            return true;
        }, cancellationToken: cancellationToken);

        return await GetByIdAsync(userId, cancellationToken);
    }

    public async Task<bool> RevokeSessionsAsync(
        string userId,
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var userReference = _firestoreDb.Collection(CollectionName).Document(userId);
        var auditReference = _firestoreDb.Collection("userAuthorizationAudit").Document();

        return await _firestoreDb.RunTransactionAsync(async transaction =>
        {
            var snapshot = await transaction.GetSnapshotAsync(userReference, cancellationToken);
            if (!snapshot.Exists)
            {
                return false;
            }

            var user = snapshot.ConvertTo<User>();
            var nextVersion = checked(user.AuthorizationVersion + 1);
            transaction.Update(userReference, nameof(User.AuthorizationVersion), nextVersion);
            transaction.Create(auditReference, new UserAuthorizationAuditEntry
            {
                ActorUserId = actorUserId,
                AffectedUserId = userId,
                Operation = "REVOKE_SESSIONS",
                AssignmentType = "SESSION",
                AssignmentValue = "ALL",
                OccurredAt = DateTime.UtcNow
            });
            return true;
        }, cancellationToken: cancellationToken);
    }

    public async Task UpdateEmailAsync(string userId, string email, CancellationToken cancellationToken = default)
    {
        await _firestoreDb.Collection(CollectionName).Document(userId)
            .UpdateAsync(nameof(User.Email), email, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<User>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        var uniqueIds = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        var users = await Task.WhenAll(uniqueIds.Select(id => GetByIdAsync(id, cancellationToken)));
        return users.Where(user => user is not null).Select(user => user!).ToList();
    }

    public async Task UpsertAsync(User user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;

        await _firestoreDb
            .Collection(CollectionName)
            .Document(user.Id)
            .SetAsync(user, SetOptions.MergeAll, cancellationToken: cancellationToken);
    }
}