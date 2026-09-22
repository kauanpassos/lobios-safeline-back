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

            // BOLA/IDOR Check
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var role = user.FindFirstValue(ClaimTypes.Role) ?? "Whistleblower";
            
            if (role != "Admin" && role != "HR" && existingCase.UserId != userId && 
                (existingCase.AssignedUserIds == null || !existingCase.AssignedUserIds.Contains(userId)))
            {
                return Results.Forbid();
            }

            var message = new CaseMessage
            {
                CaseId = caseId,
                UserId = userId,
                SenderUserId = userId,
                SenderRole = role,
                SenderType = role,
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
