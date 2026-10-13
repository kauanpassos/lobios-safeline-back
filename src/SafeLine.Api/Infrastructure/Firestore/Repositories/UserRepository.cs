using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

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
            .WhereEqualTo(nameof(User.Role), "HR")
            .GetSnapshotAsync(cancellationToken);

        var normalizedSearch = search.Trim();
        return snapshot.Documents
            .Select(document => document.ConvertTo<User>())
            .Where(user =>
                (user.Name?.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ?? false) ||
                user.Email.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))
            .OrderBy(user => user.Name ?? user.Email, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();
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