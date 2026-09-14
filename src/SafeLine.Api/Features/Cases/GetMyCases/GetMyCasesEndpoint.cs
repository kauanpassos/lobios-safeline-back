using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.GetMyCases;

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
            Console.WriteLine($"[GetMyCases] Casos encontrados: {cases.Count}");

            var response = cases.Select(c => new
            {
                c.Id,
                c.Protocol,
                c.CategoryId,
                c.Category,
                c.Content,
                c.Description,
                c.Status,
                c.CreatedAt
            });

            return Results.Ok(response);
        })
        .WithName("GetMyCases")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
