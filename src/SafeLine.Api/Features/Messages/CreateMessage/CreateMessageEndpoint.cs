using System.Security.Claims;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Messages.CreateMessage;

public record CreateMessageRequest(string Content);

public static class CreateMessageEndpoint
{
    public static void MapCreateMessageEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/cases/{caseId}/messages", async (
            string caseId,
            CreateMessageRequest request,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IMessageRepository messageRepository,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Content))
                return Results.BadRequest(new { message = "O conteúdo da mensagem é obrigatório." });

            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            // BOLA/IDOR Check via Resource Authorization
            if (!SafeLine.Api.Infrastructure.Security.ResourceAuthorization.CanCreateMessage(user, existingCase))
            {
                return Results.Forbid();
            }

            var message = new CaseMessage
            {
                CaseId = caseId,
                UserId = user.FindFirstValue(ClaimTypes.NameIdentifier),
                SenderUserId = user.FindFirstValue(ClaimTypes.NameIdentifier),
                SenderRole = user.FindFirstValue(ClaimTypes.Role) ?? "Whistleblower",
                SenderType = user.FindFirstValue(ClaimTypes.Role) ?? "Whistleblower",
                Content = request.Content,
                CreatedAt = DateTime.UtcNow,
                SentAt = DateTime.UtcNow
            };

            await messageRepository.AddAsync(message, cancellationToken);

            return Results.Created($"/api/cases/{caseId}/messages/{message.Id}", message);
        })
        .RequireAuthorization();
    }
}
