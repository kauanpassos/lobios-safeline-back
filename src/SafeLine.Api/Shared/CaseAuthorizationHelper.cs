using System.Security.Claims;
using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Shared;

public static class CaseAuthorizationHelper
{
    public static bool CanReadCaseDetails(ClaimsPrincipal user, Case caseItem)
    {
        var userId = user.GetUserId();
        var role = user.GetUserRole();
        var isHrOrAdmin = string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(role, "HR", StringComparison.OrdinalIgnoreCase) ||
                          user.IsInRole("HR") || user.IsInRole("Admin");

        return isHrOrAdmin || (!string.IsNullOrEmpty(userId) && caseItem.UserId == userId);
    }

    public static bool CanAccessCaseInteractions(ClaimsPrincipal user, Case caseItem)
    {
        return CanReadCaseDetails(user, caseItem);
    }
}
