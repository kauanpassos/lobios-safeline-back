using Google.Cloud.Firestore;

namespace SafeLine.Api.Features.Reports;

[FirestoreData]
public class Report
{
    // ID Interno do banco
    [FirestoreDocumentId]
    public string Id { get; init; } = Guid.NewGuid().ToString();
    
    // O protocolo embaralhado que será usado para buscas
    [FirestoreProperty]
    public string PublicProtocolHash { get; init; } = string.Empty;
    
    // Categoria da denúncia (Assédio, Fraude, Conduta, etc.)
    [FirestoreProperty]
    public string CategoryId { get; init; } = string.Empty;
    
    // Postagem escrita pelo colaborador
   [FirestoreProperty]
    public string Content { get; init; } = string.Empty;
    
    // Status do chamado
    [FirestoreProperty]
    public string Status { get; private set; } = "Novo";
    
    // Timestamp exato para ordenação interna no banco
    [FirestoreProperty]
    public DateTimeOffset CreatedAtInternal { get; init; } = DateTimeOffset.UtcNow;
    
    // Data para exibição ao RH (ex: 27/08/2026 - Tarde)
    [FirestoreProperty]
    public string CreatedAtWindow { get; init; } = string.Empty;
    public void UpdateStatus(string newStatus)
    {
        Status = newStatus;
    }
}