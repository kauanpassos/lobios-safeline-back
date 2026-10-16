using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Security;

public class TokenService : ITokenService
{
    private readonly IConfiguration _configuration;

    public TokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string GenerateToken(User user)
    {
        var secret = _configuration["JwtSettings:Secret"]
            ?? throw new InvalidOperationException("JwtSettings:Secret não configurado.");
        var issuer = _configuration["JwtSettings:Issuer"]
            ?? throw new InvalidOperationException("JwtSettings:Issuer não configurado.");
        var audience = _configuration["JwtSettings:Audience"]
            ?? throw new InvalidOperationException("JwtSettings:Audience não configurado.");
        if (!int.TryParse(_configuration["JwtSettings:ExpirationInMinutes"], out var expirationMinutes) || expirationMinutes is < 1 or > 1440)
        {
            throw new InvalidOperationException("JwtSettings:ExpirationInMinutes deve estar entre 1 e 1440.");
        }
        var key = Encoding.UTF8.GetBytes(secret);
        if (user.Roles.Count == 0 || user.Roles.Any(role => !ApplicationAuthorization.IsAllowedRole(role)))
        {
            throw new InvalidOperationException("O usuário não possui papéis persistidos válidos.");
        }
        if (user.Roles.Contains(ApplicationAuthorization.Admin, StringComparer.Ordinal) &&
            (!ApplicationAuthorization.IsDesignatedAdminAccount(user.Email) || !user.EmailVerified))
        {
            throw new InvalidOperationException("O papel ADMIN exige a conta administrativa designada com e-mail verificado.");
        }
        if (user.Permissions.Any(permission => !ApplicationAuthorization.IsAllowedPermission(permission)))
        {
            throw new InvalidOperationException("O usuário possui permissões persistidas inválidas.");
        }

        var roles = user.Roles.Distinct(StringComparer.Ordinal).ToArray();
        var permissions = ApplicationAuthorization.GetEffectivePermissions(
            roles,
            user.Permissions);
        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("email_verified", user.EmailVerified ? "true" : "false"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ApplicationAuthorization.AuthorizationVersionClaimType, user.AuthorizationVersion.ToString())
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(permissions.Select(permission =>
            new Claim(ApplicationAuthorization.PermissionClaimType, permission)));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(expirationMinutes),
            Issuer = issuer,
            Audience = audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key), 
                SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);

        return tokenHandler.WriteToken(token);
    }
}
