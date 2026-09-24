using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Features.Notes.CreateInternalNote;

public record CreateInternalNoteRequest(string Content);

// Retornar um DTO impede vazamento do UserId de quem criou a nota
public record InternalNoteResponse(string Id, string Content, string CreatedByRole, DateTime CreatedAt);

public class CreateInternalNoteValidator : AbstractValidator<CreateInternalNoteRequest>
{
    public CreateInternalNoteValidator()
    {
        RuleFor(x => x.Content).NotEmpty().MaximumLength(4000);
    }
}

public static class CreateInternalNoteEndpoint
{
    public static void MapCreateInternalNoteEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/cases/{caseId}/notes", async (
            string caseId,
            [FromBody] CreateInternalNoteRequest request,
            [FromServices] IValidator<CreateInternalNoteRequest> validator,
            [FromServices] ICaseRepository caseRepository,
            [FromServices] IInternalNoteRepository noteRepository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid) return Results.ValidationProblem(validationResult.ToDictionary());

            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null) return Results.NotFound(new { Message = "Caso não encontrado." });

            if (!ResourceAuthorization.CanCreateInternalNote(httpContext.User, existingCase))
            {
                return Results.Forbid();
            }

            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var role = httpContext.User.FindFirstValue(ClaimTypes.Role) ?? "Unknown";

            var note = new InternalNote
            {
                CaseId = caseId,
                Content = request.Content.Trim(),
                CreatedByUserId = userId,
                CreatedByRole = role,
                CreatedAt = DateTime.UtcNow
            };

            await noteRepository.AddAsync(note, cancellationToken);

            var response = new InternalNoteResponse(note.Id, note.Content, note.CreatedByRole, note.CreatedAt);

            return Results.Created($"/api/v1/cases/{caseId}/notes/{note.Id}", response);
        })
        .RequireAuthorization()
        .WithTags("Notes");
    }
}
