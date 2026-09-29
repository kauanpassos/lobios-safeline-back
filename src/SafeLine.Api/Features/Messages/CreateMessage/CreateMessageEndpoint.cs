using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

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
            if (!CaseAuthorizationHelper.CanAccessCaseInteractions(user, existingCase))
            {
                return Results.Forbid();
            }

            var userId = user.GetUserId() ?? string.Empty;
            var role = user.GetUserRole() ?? "Whistleblower";

            // Sanitização do conteúdo contra Stored XSS
            var rawContent = Regex.Replace(request.Content, @"<[^>]*>", string.Empty);
            var sanitizedContent = WebUtility.HtmlEncode(rawContent.Trim());

            var message = new CaseMessage
            {
                CaseId = caseId,
                UserId = userId,
                SenderUserId = userId,
                SenderRole = role,
                SenderType = role,
                Content = sanitizedContent,
                CreatedAt = DateTime.UtcNow,
                SentAt = DateTime.UtcNow
            };

            await messageRepository.AddAsync(message, cancellationToken);

            return Results.Created($"/api/cases/{caseId}/messages/{message.Id}", message);
        })
        .RequireAuthorization();
    }
}
