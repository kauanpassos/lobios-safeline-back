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
            [FromServices] IConfiguration configuration,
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
            catch (InvalidOperationException)
            {
                return Results.Unauthorized();
            }

            if (string.IsNullOrEmpty(firebaseResult.LocalId))
            {
                return Results.Unauthorized();
            }

            var authorizedEmails = configuration.GetSection("AdminSettings:AuthorizedEmails").Get<string[]>() ?? Array.Empty<string>();
            var user = await userRepository.GetByIdAsync(firebaseResult.LocalId, cancellationToken) ?? new User
            {
                Id = firebaseResult.LocalId,
                Email = firebaseResult.Email
            };

            user.Email = firebaseResult.Email;
            user.Role = authorizedEmails.Contains(firebaseResult.Email, StringComparer.OrdinalIgnoreCase) ? "Admin" : "User";
            await userRepository.UpsertAsync(user, cancellationToken);

            var customToken = tokenService.GenerateToken(user);

            return Results.Ok(new 
            { 
                Token = customToken,
                Role = user.Role,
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
