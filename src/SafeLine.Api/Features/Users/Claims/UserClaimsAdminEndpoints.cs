using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Features.Messages;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Users.Claims;

/// <summary>Persisted and effective authorization attributes returned for an application user.</summary>
public sealed record UserAuthorizationResponse(
    string Id,
    string Name,
    string Email,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> EffectivePermissions);

/// <summary>A page of users available to the current claims administrator.</summary>
public sealed record UserAuthorizationPageResponse(
    IReadOnlyList<UserAuthorizationResponse> Users,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>One audited role or permission change.</summary>
public sealed record UserAuthorizationAuditResponse(
    string Id,
    string ActorUserId,
    string AffectedUserId,
    string Operation,
    string AssignmentType,
    string AssignmentValue,
    DateTimeOffset OccurredAt);

public static class UserClaimsAdminEndpoints
{
    public static void MapUserClaimsAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/claims")
            .WithTags("User claims")
            .RequireAuthorization("ClaimsAdministration");

        group.MapGet("/users", async (
            string? search,
            int? page,
            int? pageSize,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var currentPage = page ?? 1;
            var currentPageSize = pageSize ?? 20;
            if (currentPage < 1 || currentPageSize is < 1 or > 100 ||
                search?.Trim().Length > 100)
            {
                return Results.BadRequest(new { message = "Parâmetros de pesquisa ou paginação inválidos." });
            }

            var result = await userRepository.GetUsersPageAsync(
                search,
                currentPage,
                currentPageSize,
                ApplicationAuthorization.HasRole(operatorUser, ApplicationAuthorization.Admin),
                cancellationToken);
            return Results.Ok(new UserAuthorizationPageResponse(
                result.Users.Select(ToResponse).ToArray(),
                currentPage,
                currentPageSize,
                result.TotalCount));
        })
        .WithName("ListUsersForClaimsAdministration")
        .WithSummary("Pesquisa usuários e suas atribuições de acesso.");

        group.MapGet("/users/{userId}", async (
            string userId,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var target = await userRepository.GetByIdAsync(userId, cancellationToken);
            if (target is null) return Results.NotFound(new { message = "Usuário não encontrado." });
            if (!CanManageTarget(operatorUser, target))
            {
                return Results.Forbid();
            }
            return Results.Ok(ToResponse(target));
        })
        .WithName("GetUserClaims")
        .WithSummary("Consulta as atribuições de acesso de um usuário.");

        group.MapPost("/users/{userId}/sessions/revoke", async (
            string userId,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            IHubContext<ChatHub> hubContext,
            SignalRConnectionManager connectionManager,
            CancellationToken cancellationToken) =>
        {
            var actorUserId = operatorUser.GetUserId();
            if (string.IsNullOrWhiteSpace(actorUserId))
            {
                return Results.Unauthorized();
            }
            if (string.Equals(actorUserId, userId, StringComparison.Ordinal))
            {
                return Results.Conflict(new { message = "Não é permitido revogar a própria sessão por esta operação." });
            }
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Results.BadRequest(new { message = "O identificador do usuário é obrigatório." });
            }

            var revoked = await userRepository.RevokeSessionsAsync(
                userId,
                actorUserId,
                cancellationToken);
            if (!revoked)
            {
                return Results.NotFound(new { message = "Usuário não encontrado." });
            }

            await NotifySessionsRevokedAsync(
                userId,
                hubContext,
                connectionManager,
                cancellationToken);
            return Results.NoContent();
        })
        .RequireAuthorization("AdminOnly")
        .WithName("RevokeUserSessions")
        .WithSummary("Revoga todas as sessões ativas de um usuário sem alterar suas permissões.");

        group.MapPost("/users/{userId}/roles/{role}", async (
            string userId,
            string role,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            IHubContext<ChatHub> hubContext,
            SignalRConnectionManager connectionManager,
            CancellationToken cancellationToken) =>
            await ChangeAssignmentAsync(
                userId, role, "role", true, operatorUser, userRepository,
                hubContext, connectionManager, cancellationToken))
        .WithName("GrantUserRole")
        .WithSummary("Atribui um papel permitido a um usuário.");

        group.MapDelete("/users/{userId}/roles/{role}", async (
            string userId,
            string role,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            IHubContext<ChatHub> hubContext,
            SignalRConnectionManager connectionManager,
            CancellationToken cancellationToken) =>
            await ChangeAssignmentAsync(
                userId, role, "role", false, operatorUser, userRepository,
                hubContext, connectionManager, cancellationToken))
        .WithName("RevokeUserRole")
        .WithSummary("Revoga um papel de um usuário.");

        group.MapPost("/users/{userId}/permissions/{permission}", async (
            string userId,
            string permission,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            IHubContext<ChatHub> hubContext,
            SignalRConnectionManager connectionManager,
            CancellationToken cancellationToken) =>
            await ChangeAssignmentAsync(
                userId, permission, "permission", true, operatorUser, userRepository,
                hubContext, connectionManager, cancellationToken))
        .WithName("GrantUserPermission")
        .WithSummary("Atribui uma permissão permitida a um usuário.");

        group.MapDelete("/users/{userId}/permissions/{permission}", async (
            string userId,
            string permission,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            IHubContext<ChatHub> hubContext,
            SignalRConnectionManager connectionManager,
            CancellationToken cancellationToken) =>
            await ChangeAssignmentAsync(
                userId, permission, "permission", false, operatorUser, userRepository,
                hubContext, connectionManager, cancellationToken))
        .WithName("RevokeUserPermission")
        .WithSummary("Revoga uma permissão de um usuário.");

        group.MapGet("/audit", async (
            string? userId,
            int? page,
            int? pageSize,
            ClaimsPrincipal operatorUser,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var currentPage = page ?? 1;
            var currentPageSize = pageSize ?? 50;
            if (currentPage < 1 || currentPageSize is < 1 or > 100)
            {
                return Results.BadRequest(new { message = "Parâmetros de paginação inválidos." });
            }

            if (!ApplicationAuthorization.HasRole(operatorUser, ApplicationAuthorization.Admin))
            {
                if (string.IsNullOrWhiteSpace(userId))
                {
                    return Results.Forbid();
                }

                var target = await userRepository.GetByIdAsync(userId, cancellationToken);
                if (target is null) return Results.NotFound(new { message = "Usuário não encontrado." });
                if (!CanManageTarget(operatorUser, target))
                {
                    return Results.Forbid();
                }
            }

            var entries = await userRepository.GetAuthorizationAuditPageAsync(
                userId, currentPage, currentPageSize, cancellationToken);
            return Results.Ok(entries.Select(entry => new UserAuthorizationAuditResponse(
                entry.Id,
                entry.ActorUserId,
                entry.AffectedUserId,
                entry.Operation,
                entry.AssignmentType,
                entry.AssignmentValue,
                new DateTimeOffset(DateTime.SpecifyKind(entry.OccurredAt, DateTimeKind.Utc))
            )));
        })
        .WithName("GetUserClaimsAudit")
        .WithSummary("Consulta alterações de autorização registradas.");
    }

    private static async Task NotifySessionsRevokedAsync(
        string userId,
        IHubContext<ChatHub> hubContext,
        SignalRConnectionManager connectionManager,
        CancellationToken cancellationToken)
    {
        var connectionIds = connectionManager.GetConnections(userId).ToArray();
        var memberships = connectionManager.GetUserGroupMemberships(userId);
        var groupRemovals = connectionIds
            .Where(memberships.ContainsKey)
            .SelectMany(connectionId => memberships[connectionId].Select(group =>
                hubContext.Groups.RemoveFromGroupAsync(connectionId, group, cancellationToken)))
            .ToArray();

        await Task.WhenAll(groupRemovals);

        foreach (var connectionId in connectionIds)
        {
            if (!memberships.TryGetValue(connectionId, out var groups))
            {
                continue;
            }

            foreach (var group in groups)
            {
                connectionManager.RemoveFromGroup(connectionId, group);
            }
        }

        await Task.WhenAll(connectionIds.Select(connectionId =>
            hubContext.Clients.Client(connectionId)
                .SendAsync("AuthorizationRevoked", cancellationToken)));

        foreach (var connectionId in connectionIds)
        {
            connectionManager.RemoveConnection(userId, connectionId);
        }
    }

    private static async Task<IResult> ChangeAssignmentAsync(
        string userId,
        string assignmentValue,
        string assignmentType,
        bool grant,
        ClaimsPrincipal operatorUser,
        IUserRepository userRepository,
        IHubContext<ChatHub> hubContext,
        SignalRConnectionManager connectionManager,
        CancellationToken cancellationToken)
    {
        var actorUserId = operatorUser.GetUserId();
        if (string.IsNullOrWhiteSpace(actorUserId)) return Results.Unauthorized();
        if (string.Equals(actorUserId, userId, StringComparison.Ordinal))
        {
            return Results.Conflict(new { message = "Não é permitido alterar as próprias atribuições." });
        }

        var roles = operatorUser.GetUserRoles();
        var isValidAssignment = assignmentType switch
        {
            "role" => ApplicationAuthorization.IsAllowedRole(assignmentValue) &&
                      ApplicationAuthorization.CanManageRole(roles, assignmentValue),
            "permission" => ApplicationAuthorization.CanManagePermission(roles, assignmentValue),
            _ => false
        };
        if (!isValidAssignment)
        {
            return Results.BadRequest(new { message = "Papel ou permissão inválidos para este operador." });
        }

        var target = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (target is null) return Results.NotFound(new { message = "Usuário não encontrado." });
        if (!ApplicationAuthorization.CanModifyTarget(
                roles, actorUserId, target.Id, target.Roles))
        {
            return Results.Forbid();
        }
        if (assignmentType == "role" &&
            !ApplicationAuthorization.CanAssignRoleToAccount(
                target.Email, target.EmailVerified, assignmentValue, grant))
        {
            return Results.Forbid();
        }
        if (assignmentType == "permission" &&
            !ApplicationAuthorization.CanAssignPermissionToTarget(roles, target.Roles, assignmentValue))
        {
            return Results.Forbid();
        }

        if (assignmentType == "role" &&
            !grant &&
            target.Roles.Count == 1 &&
            target.Roles.Contains(assignmentValue, StringComparer.Ordinal))
        {
            return Results.Conflict(new { message = "O usuário deve manter pelo menos um papel." });
        }

        try
        {
            var updated = await userRepository.ChangeAuthorizationAsync(
                userId,
                target.AuthorizationVersion,
                assignmentType,
                assignmentValue,
                grant,
                actorUserId,
                cancellationToken);
            if (updated is null) return Results.NotFound(new { message = "Usuário não encontrado." });

            await NotifyAuthorizationChangedAsync(userId, hubContext, connectionManager, cancellationToken);
            return Results.Ok(ToResponse(updated));
        }
        catch (InvalidOperationException exception)
        {
            return Results.Conflict(new { message = exception.Message });
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound(new { message = "Usuário não encontrado." });
        }
    }

    private static bool CanManageTarget(ClaimsPrincipal operatorUser, User target) =>
        ApplicationAuthorization.CanManageTarget(
            operatorUser.GetUserRoles(),
            target.Roles);

    private static async Task NotifyAuthorizationChangedAsync(
        string userId,
        IHubContext<ChatHub> hubContext,
        SignalRConnectionManager connectionManager,
        CancellationToken cancellationToken)
    {
        foreach (var (connectionId, groups) in connectionManager.GetUserGroupMemberships(userId))
        {
            foreach (var group in groups)
            {
                await hubContext.Groups.RemoveFromGroupAsync(connectionId, group, cancellationToken);
                connectionManager.RemoveFromGroup(connectionId, group);
            }

            await hubContext.Clients.Client(connectionId)
                .SendAsync("AuthorizationChanged", cancellationToken);
        }
    }

    private static UserAuthorizationResponse ToResponse(User user) => new(
        user.Id,
        string.IsNullOrWhiteSpace(user.Name) ? user.Email : user.Name,
        user.Email,
        user.Roles.ToArray(),
        user.Permissions.ToArray(),
        ApplicationAuthorization.GetEffectivePermissions(user.Roles, user.Permissions));
}
