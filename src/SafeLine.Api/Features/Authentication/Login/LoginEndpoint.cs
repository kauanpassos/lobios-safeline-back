using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Features.Authentication.Login;

public static class LoginEndpoint
{
    public static void MapLoginEndpoint(this WebApplication app)
    {
        app.MapPost("/api/auth/login", async (
            [FromBody] LoginRequest request,
            FirebaseAuthService firebaseAuth,
            ITokenService tokenService,
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            var authorizedEmails = configuration.GetSection("AdminSettings:AuthorizedEmails").Get<string[]>() ?? Array.Empty<string>();
            
            if (!authorizedEmails.Contains(request.Email, StringComparer.OrdinalIgnoreCase))
            {
                return Results.Forbid(); 
            }

            var firebaseResult = await firebaseAuth.LoginAsync(request, cancellationToken);

            if (firebaseResult == null || string.IsNullOrEmpty(firebaseResult.LocalId))
            {
                return Results.Unauthorized();
            }

            var user = new User
            {
                Id = firebaseResult.LocalId, 
                Email = request.Email,
                Role = "Admin"
            };

            var customToken = tokenService.GenerateToken(user);

            return Results.Ok(new { Token = customToken });
        })
        .AllowAnonymous()
        .RequireRateLimiting("StrictPublicPolicy");
    }
}
