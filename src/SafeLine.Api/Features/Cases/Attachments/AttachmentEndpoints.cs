using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.Attachments;

public static class AttachmentEndpoints
{
    private const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".gif", ".webp",
        ".doc", ".docx", ".xls", ".xlsx", ".txt", ".mp3", ".mp4"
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
            CancellationToken cancellationToken) =>
        {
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
            if (!CanAccessCase(user, existingCase))
                return Results.Forbid();

            // Validação de Magic Bytes
            using var memoryStream = new MemoryStream();
            await file.CopyToAsync(memoryStream, cancellationToken);
            memoryStream.Position = 0;

            if (!IsValidFileSignature(memoryStream, extension))
                return Results.BadRequest(new { message = "O conteúdo do arquivo não corresponde à sua extensão (Possível spoofing)." });

            // Envia para o Firebase Storage
            var storageKey = await storageService.UploadAsync(
                memoryStream,
                file.FileName,
                file.ContentType ?? "application/octet-stream",
                caseId,
                cancellationToken
            );

            var attachment = new Attachment
            {
                CaseId = caseId,
                StorageKey = storageKey,
                FileName = Path.GetFileName(file.FileName),
                ContentType = file.ContentType ?? "application/octet-stream",
                FileSize = file.Length,
                UploadedAt = DateTime.UtcNow
            };

            await attachmentRepository.AddAsync(attachment, cancellationToken);

            var downloadUrl = await storageService.GetSignedUrlAsync(storageKey, TimeSpan.FromMinutes(15), cancellationToken);

            var response = new AttachmentDto(
                attachment.Id, attachment.CaseId, attachment.FileName,
                attachment.ContentType, attachment.FileSize, attachment.UploadedAt, downloadUrl
            );

            return Results.Created($"/api/cases/{caseId}/attachments/{attachment.Id}", response);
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
            if (!CanAccessCase(user, existingCase))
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

        group.MapDelete("/{attachmentId}", [Authorize(Roles = "Admin,HR")] async (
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
    }


    private static bool CanAccessCase(ClaimsPrincipal user, Case existingCase)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = user.FindFirstValue(ClaimTypes.Role);

        if (role == "Admin" || role == "HR") return true;
        if (existingCase.UserId == userId) return true;
        if (existingCase.AssignedUserIds != null && existingCase.AssignedUserIds.Contains(userId)) return true;

        return false;
    }

    private static bool IsValidFileSignature(Stream stream, string extension)
    {
        if (stream.Length < 4) return false;

        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var bytes = reader.ReadBytes(4);
        stream.Position = 0;

        var hex = BitConverter.ToString(bytes).Replace("-", string.Empty);

        return extension.ToLower() switch
        {
            ".pdf" => hex.StartsWith("25504446"), // %PDF
            ".png" => hex.StartsWith("89504E47"),
            ".jpg" or ".jpeg" => hex.StartsWith("FFD8FF"),
            ".docx" or ".xlsx" => hex.StartsWith("504B0304"), // ZIP (Office docs)
            ".doc" or ".xls" => hex.StartsWith("D0CF11E0"),   // Office antigo
            _ => true
        };
    }
}
