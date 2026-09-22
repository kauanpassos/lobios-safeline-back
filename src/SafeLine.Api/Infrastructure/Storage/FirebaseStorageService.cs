using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using SafeLine.Api.Infrastructure.Interfaces;
namespace SafeLine.Api.Infrastructure.Storage;

public class FirebaseStorageService : IStorageService
{
    private readonly StorageClient _storageClient;
    private readonly string _bucketName;
    private readonly UrlSigner _urlSigner;

    public FirebaseStorageService(IConfiguration configuration)
    {
        _bucketName = configuration["Firebase:StorageBucket"] 
                      ?? throw new InvalidOperationException("Configuração Firebase:StorageBucket não encontrada.");
        _storageClient = StorageClient.Create();

        var credential = GoogleCredential.GetApplicationDefault();
        _urlSigner = UrlSigner.FromCredential(credential);
    }

    public async Task<string> UploadAsync(Stream contentStream, string fileName, string contentType, string caseId, CancellationToken cancellationToken = default)
    {
        var safeFileName = Path.GetFileName(fileName);
        
        var storageKey = $"cases/{caseId}/attachments/{Guid.NewGuid()}_{safeFileName}";

        await _storageClient.UploadObjectAsync(
            _bucketName,
            storageKey,
            contentType,
            contentStream,
            cancellationToken: cancellationToken
        );

        return storageKey;
    }

    public async Task<string> GetSignedUrlAsync(string storageKey, TimeSpan expirationTime, CancellationToken cancellationToken = default)
    {
        var url = await _urlSigner.SignAsync(
            _bucketName,
            storageKey,
            expirationTime,
            HttpMethod.Get,
            cancellationToken: cancellationToken);
            
        return url;
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        try
        {
            await _storageClient.DeleteObjectAsync(_bucketName, storageKey, cancellationToken: cancellationToken);
        }
        catch (Google.GoogleApiException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
        }
    }
}
