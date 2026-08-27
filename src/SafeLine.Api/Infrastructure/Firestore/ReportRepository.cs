using Google.Cloud.Firestore;
using SafeLine.Api.Features.Reports;

namespace SafeLine.Api.Infrastructure.Firestore;

public interface IReportRepository
{
    Task AddAsync(Report report, CancellationToken cancellationToken);
    
    // Método de busca
    Task<Report?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken);
}

public class ReportRepository : IReportRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "reports";

    public ReportRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task AddAsync(Report report, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        var document = collection.Document(report.Id);
        
        await document.SetAsync(report, cancellationToken: cancellationToken);
    }

    // Implementação da busca
    public async Task<Report?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        
        // Faz uma query no Firestore buscando quem tem esse exato Hash
        var query = collection.WhereEqualTo("PublicProtocolHash", protocolHash).Limit(1);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        // Se não encontrar nada, retorna nulo
        if (snapshot.Documents.Count == 0) return null;

        // Converte o documento encontrado de volta para a nossa classe Report
        return snapshot.Documents[0].ConvertTo<Report>();
    }
}