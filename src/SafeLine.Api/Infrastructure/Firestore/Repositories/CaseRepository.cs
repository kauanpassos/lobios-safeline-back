using Google.Cloud.Firestore;
using SafeLine.Api.Domain;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public class CaseRepository : ICaseRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "cases";

    public CaseRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task AddAsync(Case newCase, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        var document = collection.Document(newCase.Id);

        await document.SetAsync(newCase, cancellationToken: cancellationToken);
    }

    public async Task<Case?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(id);
        var snapshot = await document.GetSnapshotAsync(cancellationToken);

        if (!snapshot.Exists) return null;

        return snapshot.ConvertTo<Case>();
    }

    public async Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);

        var query = collection.WhereEqualTo("PublicProtocolHash", protocolHash).Limit(1);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        if (snapshot.Documents.Count == 0) return null;

        return snapshot.Documents[0].ConvertTo<Case>();
    }

    public async Task<List<Case>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        var query = collection.WhereEqualTo("UserId", userId).Limit(50);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(doc => doc.ConvertTo<Case>())
            .OrderByDescending(c => c.CreatedAt)
            .ToList();
    }

    public async Task<List<Case>> GetAllAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "O limite deve estar entre 1 e 100.");
        }

        var collection = _firestoreDb.Collection(CollectionName);

        var snapshot = await collection
            .OrderByDescending("CreatedAt")
            .Limit(limit)
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(doc => doc.ConvertTo<Case>())
            .ToList();
    }

    public async Task UpdateStatusAsync(string id, string previousStatus, string newStatus, string? changedByUserId, CancellationToken cancellationToken)
    {
        var caseRef = _firestoreDb.Collection(CollectionName).Document(id);
        var historyRef = caseRef.Collection("statusHistory").Document(); 

        var updates = new Dictionary<string, object>
        {
            { "Status", newStatus },
            { "UpdatedAt", Timestamp.GetCurrentTimestamp() }
        };

        var historyEntry = new CaseStatusHistory
        {
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ChangedByUserId = changedByUserId ?? string.Empty
        };

        var batch = _firestoreDb.StartBatch();
        batch.Update(caseRef, updates);
        batch.Set(historyRef, historyEntry);

        await batch.CommitAsync(cancellationToken);
    }

    public async Task AssignUserAsync(string caseId, string userId, string assignedByUserId, CancellationToken cancellationToken = default)
    {
        var caseRef = _firestoreDb.Collection(CollectionName).Document(caseId);
        var assignmentRef = caseRef.Collection("assignments").Document();

        var assignment = new ReportAssignment
        {
            UserId = userId,
            AssignedByUserId = assignedByUserId,
            AssignedAt = DateTime.UtcNow
        };

        var batch = _firestoreDb.StartBatch();

        batch.Set(assignmentRef, assignment);
        batch.Update(caseRef, "AssignedUserIds", FieldValue.ArrayUnion(userId));
        batch.Update(caseRef, "UpdatedAt", Timestamp.GetCurrentTimestamp());

        await batch.CommitAsync(cancellationToken);
    }

    public async Task UpdateAsync(Case caseItem, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(caseItem.Id);
        caseItem.UpdatedAt = DateTime.UtcNow;
        await document.SetAsync(caseItem, SetOptions.Overwrite, cancellationToken: cancellationToken);
    }
}
