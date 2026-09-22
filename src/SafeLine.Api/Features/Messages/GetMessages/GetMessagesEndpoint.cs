using System.Security.Claims;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Messages.GetMessages;

public static class GetMessagesEndpoint
{
    public static void MapGetMessagesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/cases/{caseId}/messages", async (
            string caseId,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IMessageRepository messageRepository,
            CancellationToken cancellationToken) =>
        {
            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            // BOLA/IDOR Check
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var role = user.FindFirstValue(ClaimTypes.Role);

            if (role != "Admin" && role != "HR" && existingCase.UserId != userId && 
                (existingCase.AssignedUserIds == null || !existingCase.AssignedUserIds.Contains(userId)))
            {
                return Results.Forbid();
            }

            var messages = await messageRepository.GetByCaseIdAsync(caseId, cancellationToken);
            return Results.Ok(messages);
        })
        .RequireAuthorization();
    }
}
