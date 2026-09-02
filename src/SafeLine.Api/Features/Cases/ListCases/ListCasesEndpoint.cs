using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.ListCases;

// DTO para o RH
public record AdminCaseResponse(string Id, string CategoryId, string Content, string Status, string CreatedAtWindow);

public static class ListCasesEndpoint
{
    public static void MapListCasesEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota GET /admin/cases
        app.MapGet("/api/v1/admin/cases", async (
            ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            var cases = await repository.GetAllAsync(cancellationToken);

            // Mapeia para o DTO de saída do RH
            var response = cases.Select(c => new AdminCaseResponse(
                c.Id,
                c.CategoryId,
                c.Content,
                c.Status,
                c.CreatedAtWindow
            )).ToList();

            return Results.Ok(response);
        })
        .RequireAuthorization()
        .WithTags("Cases");
    }
}
