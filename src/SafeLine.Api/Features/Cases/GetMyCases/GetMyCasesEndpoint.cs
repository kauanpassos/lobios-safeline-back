using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.GetMyCases;

public record MyCasesResponse(
    string Id,
    string Protocol,
    string CategoryId,
    string Category,
    string Content,
    string Description,
    string Status,
    string Priority,
    DateTime CreatedAt
);

public static class GetMyCasesEndpoint
{
    public static void MapGetMyCasesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/my", async (
            [FromServices] ICaseRepository repository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                      ?? httpContext.User.FindFirst("sub")?.Value 
                      ?? httpContext.User.FindFirst("userId")?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            Console.WriteLine($"[GetMyCases] Buscando casos para userId: {userId}");
            var cases = await repository.GetByUserIdAsync(userId, cancellationToken);
            var caseList = cases.ToList();
            Console.WriteLine($"[GetMyCases] Casos encontrados: {caseList.Count}");

            var response = caseList.Select(c => new MyCasesResponse(
                c.Id,
                string.IsNullOrWhiteSpace(c.Protocol) && !string.IsNullOrEmpty(c.Id)
                    ? c.Id[..Math.Min(8, c.Id.Length)].ToUpper()
                    : c.Protocol,
                c.CategoryId ?? "outro",
                string.IsNullOrWhiteSpace(c.Category) ? (c.CategoryId ?? "outro") : c.Category,
                c.Content ?? string.Empty,
                string.IsNullOrWhiteSpace(c.Description) ? (c.Content ?? string.Empty) : c.Description,
                string.IsNullOrWhiteSpace(c.Status) ? "Recebido" : c.Status,
                string.IsNullOrWhiteSpace(c.Priority) ? "Média" : c.Priority,
                c.CreatedAt
            ));

            return Results.Ok(response);
        })
        .WithName("GetMyCases")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
