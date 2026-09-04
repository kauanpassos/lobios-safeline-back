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

    public async Task UpsertAsync(User user, CancellationToken cancellationToken = default)
    {
        user.UpdatedAt = DateTime.UtcNow;

        await _firestoreDb
            .Collection(CollectionName)
            .Document(user.Id)
            .SetAsync(user, SetOptions.MergeAll, cancellationToken: cancellationToken);
    }
}