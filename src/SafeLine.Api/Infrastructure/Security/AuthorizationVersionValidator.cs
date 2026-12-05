using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Security;

public sealed class AuthorizationVersionValidator(IUserRepository userRepository)
{
    public async Task<User?> GetCurrentUserAsync(
        string? userId,
        string? tokenVersion,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(tokenVersion))
        {
            return null;
        }

        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        return user is not null &&
               ApplicationAuthorization.IsAuthorizationVersionCurrent(
                   user.AuthorizationVersion,
                   tokenVersion)
            ? user
            : null;
    }
}
