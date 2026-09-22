namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IStorageService
{
    /// <summary>
    /// Envia um arquivo para o bucket de armazenamento e retorna a chave interna (StorageKey).
    /// </summary>
    Task<string> UploadAsync(Stream contentStream, string fileName, string contentType, string caseId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera uma URL temporária e assinada para download seguro do arquivo.
    /// </summary>
    Task<string> GetSignedUrlAsync(string storageKey, TimeSpan expirationTime, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove o arquivo físico do bucket.
    /// </summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
}
