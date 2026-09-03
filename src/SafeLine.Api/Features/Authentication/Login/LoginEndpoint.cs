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
            // 1. Verifica se o e-mail está na lista de administradores permitidos (Correção C1)
            var authorizedEmails = configuration.GetSection("AdminSettings:AuthorizedEmails").Get<string[]>() ?? Array.Empty<string>();
            
            if (!authorizedEmails.Contains(request.Email, StringComparer.OrdinalIgnoreCase))
            {
                // Se não estiver na lista, bloqueamos antes mesmo de bater no Firebase
                return Results.Forbid(); 
            }

            // 2. Faz o login no Firebase repassando o CancellationToken
            var firebaseResult = await firebaseAuth.LoginAsync(request, cancellationToken);

            if (firebaseResult == null || string.IsNullOrEmpty(firebaseResult.LocalId))
            {
                return Results.Unauthorized();
            }

            // 3. Monta o usuário da nossa aplicação
            var user = new User
            {
                Id = firebaseResult.LocalId, 
                Email = request.Email,
                Role = "Admin" // Agora é 100% seguro conceder essa Role!
            };

            // 4. Gera o NOSSO token JWT assinado com a nossa chave secreta
            var customToken = tokenService.GenerateToken(user);

            // 5. Retorna para o cliente
            return Results.Ok(new { Token = customToken });
        })
        .AllowAnonymous()
        .RequireRateLimiting("StrictPublicPolicy");
    }
}
