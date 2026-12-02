using System.Security.Claims;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Messages.GetMessages;

public static class GetMessagesEndpoint
{
    public static void MapGetMessagesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/cases/{caseId}/messages", async (
            string caseId,
            int? limit,
            DateTime? beforeCreatedAt,
            string? beforeId,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IMessageRepository messageRepository,
            CancellationToken cancellationToken) =>
        {
            if (limit is < 1 or > 100)
            {
                return Results.BadRequest(new { message = "O limite deve estar entre 1 e 100." });
            }

            var hasCursorTimestamp = beforeCreatedAt.HasValue;
            var hasCursorId = !string.IsNullOrWhiteSpace(beforeId);
            if (hasCursorTimestamp != hasCursorId || (hasCursorTimestamp && !limit.HasValue))
            {
                return Results.BadRequest(new { message = "O cursor deve conter data e identificador e requer um limite." });
            }

            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            // BOLA/IDOR Check
            if (!CaseAuthorizationHelper.CanAccessCaseInteractions(user, existingCase))
            {
                return Results.Forbid();
            }

            var messages = await messageRepository.GetByCaseIdAsync(
                caseId,
                limit,
                beforeCreatedAt,
                beforeId,
                cancellationToken);
            return Results.Ok(messages);
        })
        .RequireAuthorization();
    }
}
