using SafeLine.Api.Domain;

namespace SafeLine.Api.Infrastructure.Security;

public interface ITokenService
{
    string GenerateToken(User user);
}