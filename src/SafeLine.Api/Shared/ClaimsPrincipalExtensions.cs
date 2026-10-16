using System.Security.Claims;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Shared;

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("sub")
            ?? user.FindFirstValue("userId");
    }

    public static string GetUserRole(this ClaimsPrincipal user)
    {
        return ApplicationAuthorization.GetPrimaryRole(user.FindAll(ClaimTypes.Role).Select(claim => claim.Value));
    }

    public static IReadOnlyList<string> GetUserRoles(this ClaimsPrincipal user) =>
        user.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).ToArray();
}
