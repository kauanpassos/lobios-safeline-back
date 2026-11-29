using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.Attachments;

public static class AttachmentEndpoints
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".gif", ".webp",
        ".doc", ".docx", ".xls", ".xlsx", ".txt", ".mp3", ".mp4"
    };

    private static readonly IReadOnlyDictionary<string, string> ContentTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".txt"] = "text/plain; charset=utf-8",
        [".mp3"] = "audio/mpeg",
        [".mp4"] = "video/mp4"
    };

    public static void MapAttachmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/cases/{caseId}/attachments")
                       .WithTags("Attachments")
                       .RequireAuthorization();

        group.MapPost("/", async (
            string caseId,
            IFormFile file,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IAttachmentRepository attachmentRepository,
            IStorageService storageService,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("SafeLine.Api.Features.Cases.Attachments");
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { message = "Nenhum arquivo foi enviado." });

            if (file.Length > MaxFileSizeBytes)
                return Results.BadRequest(new { message = "O arquivo excede o limite máximo permitido de 10 MB." });

            var extension = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
                return Results.BadRequest(new { message = $"Extensão de arquivo '{extension}' não permitida." });

            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            // BOLA/IDOR Check
            if (!CaseAuthorizationHelper.CanUploadCaseAttachments(user, existingCase))
                return Results.Forbid();

            // Validação de Magic Bytes
            using var memoryStream = new MemoryStream();
            await file.CopyToAsync(memoryStream, cancellationToken);
            memoryStream.Position = 0;

            if (!IsValidFileSignature(memoryStream, extension))
                return Results.BadRequest(new { message = "O conteúdo do arquivo não corresponde à sua extensão (Possível spoofing)." });

            var safeFileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
            var contentType = ContentTypes[extension];
            string? storageKey = null;
            Attachment? attachment = null;
            var attachmentWriteAttempted = false;

            try
            {
                storageKey = await storageService.UploadAsync(
                    memoryStream,
                    safeFileName,
                    contentType,
                    caseId,
                    cancellationToken
                );

                attachment = new Attachment
                {
                    CaseId = caseId,
                    StorageKey = storageKey,
                    FileName = safeFileName,
                    ContentType = contentType,
                    FileSize = file.Length,
                    UploadedAt = DateTime.UtcNow
                };

                attachmentWriteAttempted = true;
                await attachmentRepository.AddAsync(attachment, cancellationToken);
                var downloadUrl = await storageService.GetSignedUrlAsync(
                    storageKey,
                    TimeSpan.FromMinutes(15),
                    cancellationToken
                );

                var response = new AttachmentDto(
                    attachment.Id,
                    attachment.CaseId,
                    attachment.FileName,
                    attachment.ContentType,
                    attachment.FileSize,
                    attachment.UploadedAt,
                    downloadUrl
                );

                return Results.Created($"/api/cases/{caseId}/attachments/{attachment.Id}", response);
            }
            catch (Exception exception)
            {
                var storageCleanupCompleted = false;
                if (storageKey is not null)
                {
                    try
                    {
                        await storageService.DeleteAsync(storageKey, CancellationToken.None);
                        storageCleanupCompleted = true;
                    }
                    catch (Exception cleanupException)
                    {
                        logger.LogError(cleanupException, "Failed to remove stored object for case {CaseId} after upload failure.", caseId);
                    }
                }

                if (storageCleanupCompleted && attachmentWriteAttempted && attachment is not null)
                {
                    try
                    {
                        await attachmentRepository.DeleteAsync(attachment.Id, CancellationToken.None);
                    }
                    catch (Exception cleanupException)
                    {
                        logger.LogError(cleanupException, "Failed to remove attachment record {AttachmentId} after upload failure.", attachment.Id);
                    }
                }

                logger.LogError(exception, "Attachment upload failed for case {CaseId}.", caseId);
                throw;
            }
        })
        .DisableAntiforgery();

        group.MapGet("/", async (
            string caseId,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IAttachmentRepository attachmentRepository,
            IStorageService storageService,
            CancellationToken cancellationToken) =>
        {
            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            // BOLA/IDOR Check
            if (!CaseAuthorizationHelper.CanReadCaseAttachments(user, existingCase))
                return Results.Forbid();

            var attachments = await attachmentRepository.GetByCaseIdAsync(caseId, cancellationToken);
            var dtos = new List<AttachmentDto>();

            foreach (var item in attachments)
            {
                var downloadUrl = await storageService.GetSignedUrlAsync(item.StorageKey, TimeSpan.FromMinutes(30), cancellationToken);
                dtos.Add(new AttachmentDto(
                    item.Id, item.CaseId, item.FileName, item.ContentType,
                    item.FileSize, item.UploadedAt, downloadUrl
                ));
            }

            return Results.Ok(dtos);
        });

        group.MapDelete("/{attachmentId}", [Authorize(Policy = "AttachmentsDelete")] async (
            string caseId,
            string attachmentId,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IAttachmentRepository attachmentRepository,
            IStorageService storageService,
            CancellationToken cancellationToken) =>
        {
            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            var attachment = await attachmentRepository.GetByIdAsync(attachmentId, cancellationToken);
            if (attachment == null || attachment.CaseId != caseId)
                return Results.NotFound(new { message = "Anexo não encontrado para este caso." });

            await storageService.DeleteAsync(attachment.StorageKey, cancellationToken);
            await attachmentRepository.DeleteAsync(attachmentId, cancellationToken);

            return Results.Ok(new { message = "Anexo removido com sucesso." });
        });

        app.MapGet("/api/cases/attachments/download", (
            [FromQuery] string key,
            IWebHostEnvironment environment) =>
        {
            if (string.IsNullOrWhiteSpace(key))
                return Results.BadRequest(new { message = "Chave do arquivo não informada." });

            var storageFolder = Path.Combine(environment.ContentRootPath, "App_Data", "uploads");
            var relativePath = key.Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(storageFolder, relativePath));

            // Previne Directory Traversal
            if (!fullPath.StartsWith(storageFolder, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { message = "Caminho de arquivo inválido." });

            if (!File.Exists(fullPath))
                return Results.NotFound(new { message = "Arquivo não encontrado." });

            var ext = Path.GetExtension(fullPath);
            var contentType = ContentTypes.TryGetValue(ext, out var ct) ? ct : "application/octet-stream";
            var fileName = Path.GetFileName(fullPath);
            // Remove o prefixo guid se existir
            var cleanFileName = fileName.Contains('_') ? fileName[(fileName.IndexOf('_') + 1)..] : fileName;

            return Results.File(fullPath, contentType, cleanFileName);
        })
        .AllowAnonymous();
    }


    private static bool IsValidFileSignature(Stream stream, string extension)
    {
        if (stream.Length > int.MaxValue) return false;
        stream.Position = 0;
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var bytes = reader.ReadBytes((int)stream.Length);
        stream.Position = 0;

        return extension.ToLowerInvariant() switch
        {
            ".pdf" => StartsWith(bytes, 0x25, 0x50, 0x44, 0x46),
            ".png" => StartsWith(bytes, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            ".jpg" or ".jpeg" => StartsWith(bytes, 0xFF, 0xD8, 0xFF),
            ".gif" => StartsWith(bytes, 0x47, 0x49, 0x46, 0x38) &&
                      (StartsWith(bytes, 0x47, 0x49, 0x46, 0x38, 0x37, 0x61) ||
                       StartsWith(bytes, 0x47, 0x49, 0x46, 0x38, 0x39, 0x61)),
            ".webp" => bytes.Length >= 12 &&
                       StartsWith(bytes, 0x52, 0x49, 0x46, 0x46) &&
                       bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50,
            ".docx" or ".xlsx" => StartsWith(bytes, 0x50, 0x4B, 0x03, 0x04),
            ".doc" or ".xls" => StartsWith(bytes, 0xD0, 0xCF, 0x11, 0xE0),
            ".txt" => IsValidUtf8(bytes),
            ".mp3" => StartsWith(bytes, 0x49, 0x44, 0x33) ||
                      (bytes.Length >= 2 && bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0),
            ".mp4" => bytes.Length >= 8 && bytes[4] == 0x66 && bytes[5] == 0x74 &&
                      bytes[6] == 0x79 && bytes[7] == 0x70,
            _ => false
        };
    }

    private static bool StartsWith(byte[] bytes, params byte[] signature) =>
        bytes.AsSpan().StartsWith(signature);

    private static bool IsValidUtf8(byte[] bytes)
    {
        try
        {
            _ = new System.Text.UTF8Encoding(false, true).GetString(bytes);
            return bytes.Length > 0;
        }
        catch (System.Text.DecoderFallbackException)
        {
            return false;
        }
    }
}
