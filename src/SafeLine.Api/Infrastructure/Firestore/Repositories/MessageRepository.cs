using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public class MessageRepository : IMessageRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "messages";

    public MessageRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task AddAsync(CaseMessage message, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(message.Id);
        await document.SetAsync(message, cancellationToken: cancellationToken);
    }

    public async Task<List<CaseMessage>> GetByCaseIdAsync(
        string caseId,
        int? limit = null,
        DateTime? beforeCreatedAt = null,
        string? beforeId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _firestoreDb.Collection(CollectionName)
            .WhereEqualTo("CaseId", caseId);

        if (limit is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "O limite deve estar entre 1 e 100.");
        }

        if (limit.HasValue)
        {
            query = query
                .OrderByDescending("CreatedAt")
                .OrderByDescending(FieldPath.DocumentId)
                .Limit(limit.Value);

            if (beforeCreatedAt.HasValue && !string.IsNullOrWhiteSpace(beforeId))
            {
                query = query.StartAfter(beforeCreatedAt.Value, beforeId);
            }
        }
        else
        {
            query = query
                .OrderBy("CreatedAt")
                .OrderBy(FieldPath.DocumentId);
        }

        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        var messages = snapshot.Documents
            .Select(doc => doc.ConvertTo<CaseMessage>())
            .ToList();

        if (limit.HasValue)
        {
            messages.Reverse();
        }

        return messages;
    }
}
