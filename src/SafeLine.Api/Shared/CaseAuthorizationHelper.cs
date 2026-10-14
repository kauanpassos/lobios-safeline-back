using System.Security.Claims;
using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Shared;

public static class CaseAuthorizationHelper
{
    public static bool CanViewCasePriority(ClaimsPrincipal user)
    {
        var role = user.GetUserRole();
        return string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "HR", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "HR_MANAGER", StringComparison.OrdinalIgnoreCase) ||
               user.IsInRole("Admin") ||
               user.IsInRole("HR") ||
               user.IsInRole("HR_MANAGER");
    }

    public static bool CanReadCaseDetails(ClaimsPrincipal user, Case caseItem)
    {
        var userId = user.GetUserId();
        var role = user.GetUserRole();

        // Identifica claramente o papel do usuário
        var isAdmin = string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) || user.IsInRole("Admin");
        var isHrManager = string.Equals(role, "HR_MANAGER", StringComparison.OrdinalIgnoreCase) || user.IsInRole("HR_MANAGER");
        var isHr = string.Equals(role, "HR", StringComparison.OrdinalIgnoreCase) || user.IsInRole("HR");

        if (isAdmin || isHrManager)
        {
            return true;
        }

        if (!string.IsNullOrEmpty(userId) && caseItem.UserId == userId)
        {
            return true;
        }

        if (isHr && !string.IsNullOrEmpty(userId))
        {
            return caseItem.AssignedUserIds != null && caseItem.AssignedUserIds.Contains(userId);
        }

        // Bloqueia qualquer outro cenário não previsto
        return false;
    }

    public static bool CanAccessCaseInteractions(ClaimsPrincipal user, Case caseItem)
    {
        // Centraliza a regra de negócio de interações (chat/eventos) com a regra de leitura
        return CanReadCaseDetails(user, caseItem);
    }
}
