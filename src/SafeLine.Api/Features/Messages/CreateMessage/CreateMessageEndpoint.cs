using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Messages.CreateMessage;
public record CreateMessageRequest(string? Id, string Content);

public static class CreateMessageEndpoint
{
    private const int MaxMessageLength = 5000;

    public static void MapCreateMessageEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/cases/{caseId}/messages", async (
            string caseId,
            CreateMessageRequest request,
            ClaimsPrincipal user,
            ICaseRepository caseRepository,
            IMessageRepository messageRepository,
            IHubContext<ChatHub> hubContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Content))
                return Results.BadRequest(new { message = "O conteúdo da mensagem é obrigatório." });

            var content = request.Content.Trim();
            if (content.Length > MaxMessageLength)
                return Results.BadRequest(new { message = $"A mensagem não pode exceder {MaxMessageLength} caracteres." });

            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
                return Results.NotFound(new { message = "Caso não encontrado." });

            // BOLA/IDOR Check protegido pelo helper
            if (!CaseAuthorizationHelper.CanAccessCaseInteractions(user, existingCase))
            {
                return Results.Forbid();
            }

            var userId = user.GetUserId();
            if (string.IsNullOrWhiteSpace(userId))
                return Results.Unauthorized();

            var role = user.GetUserRole() ?? "User";

            var messageId = string.IsNullOrWhiteSpace(request.Id) ? Guid.NewGuid().ToString() : request.Id;

            var message = new CaseMessage
            {
                Id = messageId, // Garante a idempotência
                CaseId = caseId,
                UserId = userId,
                SenderUserId = userId,
                SenderRole = role,
                SenderType = role,
                Content = content,
                CreatedAt = DateTime.UtcNow,
                SentAt = DateTime.UtcNow
            };

            await messageRepository.AddAsync(message, cancellationToken);
            await hubContext.Clients.Group(caseId).SendAsync("ReceiveMessage", message, cancellationToken);

            return Results.Created($"/api/cases/{caseId}/messages/{message.Id}", message);
        })
        .RequireAuthorization();
    }
}
