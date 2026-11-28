using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.GetCase;

public record GetCaseResponse(
    string Id,
    string Protocol,
    string CategoryId,
    string Category,
    string Title,
    string Content,
    string Description,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Priority,
    string CreatedAtWindow,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? AssignedUserIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AssignedUserSummary>? AssignedUsers,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ReporterName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ReporterDepartment
);

public record AssignedUserSummary(string Id, string Name);

public static class GetCaseEndpoint
{
    public static void MapGetCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/{id}", [Authorize] async (
            string id,
            [FromServices] ICaseRepository repository,
            [FromServices] IUserRepository userRepository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.GetUserId();

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var caseItem = await repository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null)
            {
                return Results.NotFound(new { error = "Denúncia não encontrada." });
            }

            if (!CaseAuthorizationHelper.CanReadCaseDetails(httpContext.User, caseItem))
            {
                return Results.Forbid(); 
            }

            var canViewPriority = CaseAuthorizationHelper.CanViewCasePriority(httpContext.User);
            var canViewReporter = ApplicationAuthorization.HasPermission(
                httpContext.User,
                ApplicationAuthorization.ReadAllCases);
            var assignedUserIds = canViewPriority
                ? caseItem.AssignedUserIds?.ToArray() ?? Array.Empty<string>()
                : null;
            var assignedUsers = assignedUserIds is null
                ? null
                : (await userRepository.GetByIdsAsync(assignedUserIds, cancellationToken))
                    .Select(user => new AssignedUserSummary(
                        user.Id,
                        string.IsNullOrWhiteSpace(user.Name) ? user.Email : user.Name))
                    .ToArray();
            var reporterUserId = caseItem.UserId;
            var reporter = canViewReporter && !string.IsNullOrWhiteSpace(reporterUserId)
                ? await userRepository.GetByIdAsync(reporterUserId, cancellationToken)
                : null;

            var response = new GetCaseResponse(
                caseItem.Id,
                ProtocolGenerator.FormatProtocol(caseItem.Protocol, caseItem.Id),
                caseItem.CategoryId,
                caseItem.Category,
                caseItem.Title,
                caseItem.Content,
                caseItem.Description,
                caseItem.Status,
                canViewPriority ? caseItem.Priority : null,
                caseItem.CreatedAtWindow,
                caseItem.CreatedAt,
                caseItem.UpdatedAt,
                assignedUserIds,
                assignedUsers,
                reporter?.Name,
                reporter?.Department
            );

            return Results.Ok(response);
        })
        .WithName("GetCase")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
