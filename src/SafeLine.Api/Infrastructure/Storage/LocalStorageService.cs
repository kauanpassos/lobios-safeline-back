using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Storage;

public class LocalStorageService : IStorageService
{
    private readonly string _storageFolder;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public LocalStorageService(IWebHostEnvironment environment, IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
        _storageFolder = Path.Combine(environment.ContentRootPath, "App_Data", "uploads");

        if (!Directory.Exists(_storageFolder))
        {
            Directory.CreateDirectory(_storageFolder);
        }
    }

    public async Task<string> UploadAsync(
        Stream contentStream,
        string fileName,
        string contentType,
        string caseId,
        CancellationToken cancellationToken = default)
    {
        var safeFileName = Path.GetFileName(fileName);
        var fileId = $"{Guid.NewGuid():N}_{safeFileName}";
        var relativePath = Path.Combine(caseId, fileId);
        var fullPath = Path.Combine(_storageFolder, relativePath);

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        contentStream.Position = 0;
        using var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await contentStream.CopyToAsync(fileStream, cancellationToken);

        // Retorna a chave com barras normais para compatibilidade
        return relativePath.Replace('\\', '/');
    }

    public Task<string> GetSignedUrlAsync(
        string storageKey,
        TimeSpan expirationTime,
        CancellationToken cancellationToken = default)
    {
        var request = _httpContextAccessor.HttpContext?.Request;
        var baseUrl = request != null 
            ? $"{request.Scheme}://{request.Host}" 
            : "http://localhost:5016";

        var normalizedKey = Uri.EscapeDataString(storageKey);
        var downloadUrl = $"{baseUrl}/api/cases/attachments/download?key={normalizedKey}";

        return Task.FromResult(downloadUrl);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var relativePath = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(_storageFolder, relativePath);

        if (File.Exists(fullPath))
        {
            try
            {
                File.Delete(fullPath);
            }
            catch
            {
                // Silencia falha se já foi excluído
            }
        }

        return Task.CompletedTask;
    }
}
