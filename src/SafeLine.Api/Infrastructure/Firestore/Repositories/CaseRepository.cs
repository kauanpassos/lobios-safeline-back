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

        return MapDocumentToCase(snapshot);
    }

    public async Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);

        var query = collection.WhereEqualTo("PublicProtocolHash", protocolHash).Limit(1);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        if (snapshot.Documents.Count == 0) return null;

        return MapDocumentToCase(snapshot.Documents[0]);
    }

    public async Task<List<Case>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return new List<Case>();

        try
        {
            var collection = _firestoreDb.Collection(CollectionName);

            var queryUpper = collection.WhereEqualTo("UserId", userId);
            var snapshotUpper = await queryUpper.GetSnapshotAsync(cancellationToken);

            var queryLower = collection.WhereEqualTo("userId", userId);
            var snapshotLower = await queryLower.GetSnapshotAsync(cancellationToken);

            var combinedDocs = snapshotUpper.Documents
                .Concat(snapshotLower.Documents)
                .GroupBy(d => d.Id)
                .Select(g => g.First());

            return combinedDocs
                .Select(MapDocumentToCase)
                .OrderByDescending(c => c.CreatedAt)
                .Take(50)
                .ToList();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[CaseRepository] Error fetching cases for UserId {userId}: {ex.Message}");
            return new List<Case>();
        }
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
            .Select(MapDocumentToCase)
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

    private static Case MapDocumentToCase(DocumentSnapshot doc)
    {
        try
        {
            return doc.ConvertTo<Case>();
        }
        catch
        {
            var dict = doc.ToDictionary();
            return new Case
            {
                Id = doc.Id,
                CategoryId = dict.TryGetValue("CategoryId", out var catId) ? Convert.ToString(catId) ?? "outro" : "outro",
                Category = dict.TryGetValue("Category", out var cat) ? Convert.ToString(cat) ?? "Outro" : "Outro",
                Title = dict.TryGetValue("Title", out var title) ? Convert.ToString(title) ?? string.Empty : string.Empty,
                Content = dict.TryGetValue("Content", out var content) ? Convert.ToString(content) ?? string.Empty : string.Empty,
                Description = dict.TryGetValue("Description", out var desc) ? Convert.ToString(desc) ?? string.Empty : string.Empty,
                PublicProtocolHash = dict.TryGetValue("PublicProtocolHash", out var hash) ? Convert.ToString(hash) ?? string.Empty : string.Empty,
                Status = dict.TryGetValue("Status", out var st) ? Convert.ToString(st) ?? "Recebido" : "Recebido",
                Priority = dict.TryGetValue("Priority", out var pr) ? Convert.ToString(pr) ?? "Média" : "Média",
                CreatedAtWindow = dict.TryGetValue("CreatedAtWindow", out var win) ? Convert.ToString(win) ?? "Recente" : "Recente",
                UserId = dict.TryGetValue("UserId", out var uid) ? Convert.ToString(uid) : null,
                CreatedAt = ParseDateTimeOrDefault(dict, "CreatedAt"),
                UpdatedAt = ParseDateTimeOrDefault(dict, "UpdatedAt")
            };
        }
    }

    private static DateTime ParseDateTimeOrDefault(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var val) && val != null)
        {
            if (val is Timestamp ts) return ts.ToDateTime();
            if (val is DateTime dt) return dt;
            if (DateTime.TryParse(Convert.ToString(val), out var parsed)) return parsed;
        }
        return DateTime.UtcNow;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var docRef = _firestoreDb.Collection(CollectionName).Document(id);
        var snapshot = await docRef.GetSnapshotAsync(cancellationToken);

        if (!snapshot.Exists)
        {
            return false;
        }

        await docRef.DeleteAsync(cancellationToken: cancellationToken);
        return true;
    }
}
