using System.Security.Claims;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Shared;

public static class CaseAuthorizationHelper
{
    public static bool CanViewCasePriority(ClaimsPrincipal user)
    {
        return ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.ManageCasePriority);
    }

    public static bool CanReadCaseDetails(ClaimsPrincipal user, Case caseItem)
    {
        var userId = user.GetUserId();
        if (ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.ReadAllCases))
        {
            return true;
        }

        return !string.IsNullOrEmpty(userId) &&
               string.Equals(caseItem.UserId, userId, StringComparison.Ordinal);
    }

    public static bool CanAccessCaseInteractions(ClaimsPrincipal user, Case caseItem)
    {
        return CanReadCaseDetails(user, caseItem) &&
               ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.ReadMessages);
    }

    public static bool CanWriteCaseInteractions(ClaimsPrincipal user, Case caseItem) =>
        CanReadCaseDetails(user, caseItem) &&
        ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.WriteMessages);

    public static bool CanReadCaseAttachments(ClaimsPrincipal user, Case caseItem) =>
        CanReadCaseDetails(user, caseItem) &&
        ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.ReadAttachments);

    public static bool CanUploadCaseAttachments(ClaimsPrincipal user, Case caseItem) =>
        CanReadCaseDetails(user, caseItem) &&
        ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.UploadAttachments);

    public static bool CanManageCaseStatus(ClaimsPrincipal user) =>
        ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.ManageCaseStatus);

    public static bool CanAssignCases(ClaimsPrincipal user) =>
        ApplicationAuthorization.HasPermission(user, ApplicationAuthorization.AssignCases);
}
