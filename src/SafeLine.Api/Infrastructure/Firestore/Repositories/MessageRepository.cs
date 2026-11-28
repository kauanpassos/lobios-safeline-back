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

    public async Task<List<CaseMessage>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default)
    {
        var query = _firestoreDb.Collection(CollectionName)
            .WhereEqualTo("CaseId", caseId)
            .OrderBy("CreatedAt");

        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(doc => doc.ConvertTo<CaseMessage>())
            .OrderBy(message => message.CreatedAt)
            .ThenBy(message => message.Id, StringComparer.Ordinal)
            .ToList();
    }
}
