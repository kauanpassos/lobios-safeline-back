using System.Security.Claims;
using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Security;

public static class Roles
{
    public const string Admin = "ADMIN";
    public const string HrManager = "HR_MANAGER";
    public const string Hr = "HR";
    public const string Collaborator = "COLLABORATOR";
}

public static class ResourceAuthorization
{
    public static string? GetUserId(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) ??
        user.FindFirstValue("sub") ??
        user.FindFirstValue("userId");

    public static string? GetUserRole(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Role)?.ToUpperInvariant();

    private static bool IsElevatedRole(string? role) =>
        role == Roles.Admin || role == Roles.HrManager || role == Roles.Hr;

    public static bool CanReadCase(ClaimsPrincipal user, Case caseItem)
    {
        var role = GetUserRole(user);
        var userId = GetUserId(user);

        if (IsElevatedRole(role)) return true;
        
        if (userId != null && caseItem.UserId == userId) return true; 
        
        return false;
    }

    public static bool CanListAllCases(ClaimsPrincipal user)
    {
        return IsElevatedRole(GetUserRole(user));
    }

    public static bool CanReadMessages(ClaimsPrincipal user, Case caseItem)
    {
        return CanReadCase(user, caseItem);
    }

    public static bool CanCreateMessage(ClaimsPrincipal user, Case caseItem)
    {
        // Se a denúncia está encerrada, NINGUÉM pode mandar mensagem
        if (caseItem.Status == CaseStatus.Encerrado) return false;
        
        return CanReadCase(user, caseItem);
    }

    public static bool CanViewAttachment(ClaimsPrincipal user, Case caseItem)
    {
        return CanReadCase(user, caseItem);
    }

    public static bool CanUploadAttachment(ClaimsPrincipal user, Case caseItem)
    {
        if (caseItem.Status == CaseStatus.Encerrado) return false;
        
        return CanReadCase(user, caseItem);
    }

    public static bool CanDeleteAttachment(ClaimsPrincipal user, Case caseItem)
    {
        var role = GetUserRole(user);
        return IsElevatedRole(role); 
    }

    public static bool CanChangeStatus(ClaimsPrincipal user, Case caseItem)
    {
        return IsElevatedRole(GetUserRole(user));
    }

    public static bool CanChangePriority(ClaimsPrincipal user, Case caseItem)
    {
        return IsElevatedRole(GetUserRole(user));
    }

    public static bool CanCloseCase(ClaimsPrincipal user, Case caseItem)
    {
        return IsElevatedRole(GetUserRole(user));
    }

    public static bool CanAssignCase(ClaimsPrincipal user, Case caseItem)
    {
        return IsElevatedRole(GetUserRole(user));
    }

    public static bool CanReadInternalNote(ClaimsPrincipal user, Case caseItem)
    {
        var role = GetUserRole(user);
        return IsElevatedRole(role); 
    }

    public static bool CanCreateInternalNote(ClaimsPrincipal user, Case caseItem)
    {
        return CanReadInternalNote(user, caseItem);
    }
}
