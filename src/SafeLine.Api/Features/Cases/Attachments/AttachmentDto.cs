namespace SafeLine.Api.Features.Cases.Attachments;

public record AttachmentDto(
    string Id,
    string CaseId,
    string FileName,
    string ContentType,
    long FileSize,
    DateTime UploadedAt,
    string? DownloadUrl = null
);
