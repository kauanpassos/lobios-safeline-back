using System.Security.Claims;
using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Shared;

public static class CaseAuthorizationHelper
{
    public static bool CanReadCaseDetails(ClaimsPrincipal user, Case caseItem)
    {
        var userId = user.GetUserId();
        var isHrOrAdmin = user.IsInRole("HR") || user.IsInRole("Admin");

        return isHrOrAdmin || (!string.IsNullOrEmpty(userId) && caseItem.UserId == userId);
    }

    public static bool CanAccessCaseInteractions(ClaimsPrincipal user, Case caseItem)
    {
        return CanReadCaseDetails(user, caseItem);
    }
}
