using SafeLine.Api.Infrastructure.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace SafeLine.Api.Features.Cases.ListCases;

// DTO de resposta administrativa
public record AdminCaseResponse(string Id, string CategoryId, string Content, string Status, string CreatedAtWindow);

public static class ListCasesEndpoint
{
    public static void MapListCasesEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota GET /admin/cases
        app.MapGet("/api/v1/admin/cases", async (
            ICaseRepository repository,
            [FromQuery] int? limit,
            CancellationToken cancellationToken) =>
        {
            var pageSize = limit ?? 50;
            if (pageSize is < 1 or > 100)
            {
                return Results.BadRequest(new { Message = "O limite deve estar entre 1 e 100." });
            }

            var cases = await repository.GetAllAsync(pageSize, cancellationToken);

            // Mapeia as entidades para o DTO de resposta administrativa.
            var response = cases.Select(c => new AdminCaseResponse(
                c.Id,
                c.CategoryId,
                c.Content,
                c.Status,
                c.CreatedAtWindow
            )).ToList();

            return Results.Ok(response);
        })
        .RequireAuthorization("AdminOnly")
        .WithTags("Cases");
    }
}
