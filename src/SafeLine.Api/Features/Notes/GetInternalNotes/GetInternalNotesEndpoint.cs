using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Features.Notes.GetInternalNotes;

public record InternalNoteResponse(string Id, string Content, string CreatedByRole, DateTime CreatedAt);

public static class GetInternalNotesEndpoint
{
    public static void MapGetInternalNotesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/{caseId}/notes", async (
            string caseId,
            [FromServices] ICaseRepository caseRepository,
            [FromServices] IInternalNoteRepository noteRepository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var existingCase = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (existingCase == null)
            {
                return Results.NotFound(new { Message = "Caso não encontrado." });
            }

            if (!ResourceAuthorization.CanReadInternalNote(httpContext.User, existingCase))
            {
                return Results.Forbid();
            }

            var notes = await noteRepository.GetByCaseIdAsync(caseId, cancellationToken);
            
            var response = notes.Select(n => new InternalNoteResponse(
                n.Id,
                n.Content,
                n.CreatedByRole,
                n.CreatedAt
            ));

            return Results.Ok(response);
        })
        .RequireAuthorization()
        .WithTags("Notes");
    }
}
