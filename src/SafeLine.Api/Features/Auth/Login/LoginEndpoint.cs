using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Features.Auth.Login;

public static class LoginEndpoint
{
    public static void MapLoginEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (
            [FromBody] LoginRequest request,
            [FromServices] FirebaseAuthService firebaseAuth,
            [FromServices] ITokenService tokenService,
            [FromServices] IUserRepository userRepository,
            [FromServices] ILogger<FirebaseAuthService> logger,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new { message = "E-mail e senha são obrigatórios." });
            }

            AuthResponse firebaseResult;
            try
            {
                firebaseResult = await firebaseAuth.LoginAsync(request, cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                if (ex is FirebaseAuthenticationException firebaseException)
                {
                    logger.LogWarning(
                        "Firebase Authentication failed. HTTP Status: {FirebaseHttpStatus}. Firebase Error Code: {FirebaseErrorCode}.",
                        firebaseException.FirebaseHttpStatus,
                        firebaseException.ErrorCode);
                }

                return Results.Json(new { message = ex.Message }, statusCode: StatusCodes.Status401Unauthorized);
            }

            if (string.IsNullOrEmpty(firebaseResult.LocalId))
            {
                return Results.Unauthorized();
            }

            var existingUser = await userRepository.GetByIdAsync(firebaseResult.LocalId, cancellationToken);
            var user = existingUser ?? new User
            {
                Id = firebaseResult.LocalId,
                Email = firebaseResult.Email,
                Roles = [ApplicationAuthorization.Collaborator],
                AuthorizationVersion = 1
            };

            user.Email = firebaseResult.Email;
            var resetAuthorization = existingUser is null ||
                user.AuthorizationVersion == 0 ||
                user.Roles.Count == 0 ||
                user.Roles.Any(role => !ApplicationAuthorization.IsAllowedRole(role)) ||
                user.Permissions.Any(permission => !ApplicationAuthorization.IsAllowedPermission(permission));
            if (resetAuthorization)
            {
                user.Roles = [ApplicationAuthorization.Collaborator];
                user.Permissions = [];
                user.AuthorizationVersion = existingUser is null || existingUser.AuthorizationVersion == 0
                    ? 1
                    : checked(existingUser.AuthorizationVersion + 1);
            }

            var previousRoles = user.Roles.ToArray();
            var emailVerificationChanged = user.EmailVerified != firebaseResult.EmailVerified;
            user.EmailVerified = firebaseResult.EmailVerified;
            user.Roles = ApplicationAuthorization.NormalizeRolesForAccount(
                user.Email,
                user.Roles,
                firebaseResult.EmailVerified).ToList();
            var rolesChanged = !previousRoles.ToHashSet(StringComparer.Ordinal)
                .SetEquals(user.Roles);
            var authorizationChanged = rolesChanged ||
                (emailVerificationChanged &&
                 ApplicationAuthorization.IsDesignatedAdminAccount(user.Email));
            if (authorizationChanged && existingUser is not null && !resetAuthorization)
            {
                user.AuthorizationVersion = checked(user.AuthorizationVersion + 1);
            }

            user.UpdatedAt = DateTime.UtcNow;
            if (resetAuthorization || rolesChanged || emailVerificationChanged)
            {
                await userRepository.UpsertAsync(user, cancellationToken);
            }
            else
            {
                await userRepository.UpdateEmailAsync(user.Id, user.Email, cancellationToken);
            }

            var customToken = tokenService.GenerateToken(user);

            return Results.Ok(new 
            { 
                Token = customToken,
                Role = ApplicationAuthorization.GetPrimaryRole(user.Roles),
                Roles = user.Roles,
                Permissions = ApplicationAuthorization.GetEffectivePermissions(user.Roles, user.Permissions),
                UserId = user.Id,
                Email = user.Email
            });
        })
        .WithName("Login")
        .WithTags("Auth")
        .AllowAnonymous()
        .RequireRateLimiting("StrictPublicPolicy");
    }
}
