using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Users.GetMe;

public static class GetMeEndpoint
{
    public static void MapGetMeEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/users/me", [Authorize] async (
            HttpContext httpContext,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) 
                      ?? httpContext.User.FindFirstValue("sub") 
                      ?? httpContext.User.FindFirstValue("userId");

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var user = await userRepository.GetByIdAsync(userId, cancellationToken);
            if (user == null)
            {
                return Results.NotFound(new { error = "Usuário não encontrado." });
            }

            return Results.Ok(new
            {
                id = user.Id,
                name = !string.IsNullOrWhiteSpace(user.Name) ? user.Name : user.Email,
                email = user.Email,
                role = ApplicationAuthorization.GetPrimaryRole(user.Roles),
                roles = user.Roles,
                permissions = ApplicationAuthorization.GetEffectivePermissions(user.Roles, user.Permissions),
                department = user.Department,
                joinedAt = user.CreatedAt.ToString("o")
            });
        })
        .WithName("GetMe")
        .WithTags("Users");

        app.MapPost("/api/v1/users/me/refresh", [Authorize] async (
            HttpContext httpContext,
            IUserRepository userRepository,
            ITokenService tokenService,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? httpContext.User.FindFirstValue("sub")
                      ?? httpContext.User.FindFirstValue("userId");

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var user = await userRepository.GetByIdAsync(userId, cancellationToken);
            if (user is null)
            {
                return Results.Unauthorized();
            }

            if (user.Roles.Count == 0 ||
                user.Roles.Any(role => !ApplicationAuthorization.IsAllowedRole(role)))
            {
                return Results.Forbid();
            }

            var normalizedRoles = ApplicationAuthorization.NormalizeRolesForAccount(
                user.Email,
                user.Roles,
                user.EmailVerified).ToList();
            if (!normalizedRoles.SequenceEqual(user.Roles, StringComparer.Ordinal))
            {
                user.Roles = normalizedRoles;
                user.AuthorizationVersion = checked(user.AuthorizationVersion + 1);
                await userRepository.UpsertAsync(user, cancellationToken);
            }

            var token = tokenService.GenerateToken(user);
            return Results.Ok(new
            {
                token,
                role = ApplicationAuthorization.GetPrimaryRole(user.Roles),
                roles = user.Roles,
                permissions = ApplicationAuthorization.GetEffectivePermissions(user.Roles, user.Permissions),
                userId = user.Id,
                email = user.Email
            });
        })
        .WithName("RefreshAuthorization")
        .WithTags("Users");
    }

}
