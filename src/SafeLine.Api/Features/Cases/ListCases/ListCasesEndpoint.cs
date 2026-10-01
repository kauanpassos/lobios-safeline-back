using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.ListCases;

// DTO de resposta administrativa
public record AdminCaseResponse(string Id, string CategoryId, string Title, string Description, string Status, string CreatedAtWindow, DateTime? CreatedAt = null);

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
                c.Title ?? c.Content ?? string.Empty,
                c.Description ?? c.Content ?? string.Empty,
                c.Status,
                c.CreatedAtWindow,
                c.CreatedAt
            )).ToList();

            return Results.Ok(response);
        })
        .RequireAuthorization(new AuthorizeAttribute { Roles = "Admin,HR" })
        .WithTags("Cases");
    }
}
