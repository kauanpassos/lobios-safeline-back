using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Security;

public interface ITokenService
{
    string GenerateToken(User user);
}