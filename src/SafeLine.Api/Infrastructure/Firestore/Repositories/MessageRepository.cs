using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Models;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public sealed class MessageRepository : IMessageRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "Messages";

    public MessageRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task CreateAsync(CaseMessage message, CancellationToken cancellationToken)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(message.Id);
        await document.SetAsync(message, cancellationToken: cancellationToken);
    }

    public async Task<IEnumerable<CaseMessage>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken)
    {
        var snapshot = await _firestoreDb
            .Collection(CollectionName)
            .WhereEqualTo(nameof(CaseMessage.CaseId), caseId)
            .OrderBy(nameof(CaseMessage.CreatedAt))
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(document => document.ConvertTo<CaseMessage>())
            .ToList();
    }
}