using SafeLine.Api.Infrastructure.Interfaces;
namespace SafeLine.Api.Features.Reports;

// DTO para o RH
public record AdminReportResponse(string Id, string CategoryId, string Content, string Status, string CreatedAtWindow);

public static class GetAdminReportsEndpoint
{
    public static void MapGetAdminReportsEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota GET /admin/reports
        app.MapGet("/api/v1/admin/reports", async (
            IReportRepository repository,
            CancellationToken cancellationToken) =>
        {
            var reports = await repository.GetAllAsync(cancellationToken);

            // Mapeia para o DTO de saída do RH
            var response = reports.Select(r => new AdminReportResponse(
                r.Id,
                r.CategoryId,
                r.Content,
                r.Status,
                r.CreatedAtWindow
            )).ToList();

            return Results.Ok(response);
        })
        .RequireAuthorization()
        .WithTags("Admin");
    }
}