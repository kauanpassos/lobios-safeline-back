using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Security;

public static class ApplicationAuthorization
{
    public const string PermissionClaimType = "permission";
    public const string AuthorizationVersionClaimType = "authorization_version";

    public const string Collaborator = "COLLABORATOR";
    public const string Hr = "HR";
    public const string HrAdmin = "HR_ADMIN";
    public const string Admin = "ADMIN";
    public const string DesignatedAdminEmail = "admin@lobios.com.br";
    public const string DevelopmentAdminEmail = "kauansilva16ksp@gmail.com";
    public const string AbelAdminEmail = "abeladm@gmail.com";
    private static readonly HashSet<string> DesignatedAdminEmails =
        [DesignatedAdminEmail, DevelopmentAdminEmail, AbelAdminEmail];

    public const string ReadAllCases = "cases.read.all";
    public const string ManageCaseStatus = "cases.status.manage";
    public const string ManageCasePriority = "cases.priority.manage";
    public const string AssignCases = "cases.assign";
    public const string DeleteCases = "cases.delete";
    public const string ReadMessages = "messages.read";
    public const string WriteMessages = "messages.write";
    public const string ReadAttachments = "attachments.read";
    public const string UploadAttachments = "attachments.upload";
    public const string DeleteAttachments = "attachments.delete";

    private static readonly HashSet<string> AllowedRoles =
        [Collaborator, Hr, HrAdmin, Admin];

    private static readonly HashSet<string> AllowedPermissions =
    [
        ReadAllCases,
        ManageCaseStatus,
        ManageCasePriority,
        AssignCases,
        DeleteCases,
        ReadMessages,
        WriteMessages,
        ReadAttachments,
        UploadAttachments,
        DeleteAttachments
    ];

    private static readonly HashSet<string> HrAdminManageablePermissions =
    [
        ReadAllCases,
        ManageCaseStatus,
        ManageCasePriority,
        AssignCases,
        ReadMessages,
        WriteMessages,
        ReadAttachments,
        UploadAttachments
    ];

    private static readonly HashSet<string> CollaboratorPermissions =
    [
        ReadMessages,
        WriteMessages,
        ReadAttachments,
        UploadAttachments
    ];

    public static bool IsAllowedRole(string? role) =>
        role is not null && AllowedRoles.Contains(role);

    public static bool IsAllowedPermission(string? permission) =>
        permission is not null && AllowedPermissions.Contains(permission);

    public static bool IsDesignatedAdminAccount(string? email) =>
        email is not null &&
        DesignatedAdminEmails.Contains(email.Trim(), StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> NormalizeRolesForAccount(
        string email,
        IEnumerable<string> roles,
        bool emailVerified)
    {
        if (IsDesignatedAdminAccount(email) && emailVerified)
        {
            return [Admin];
        }

        var normalizedRoles = roles
            .Where(IsAllowedRole)
            .Where(role => !string.Equals(role, Admin, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return normalizedRoles.Length == 0 ? [Collaborator] : normalizedRoles;
    }

    public static bool CanAssignRoleToAccount(
        string? email,
        bool emailVerified,
        string role,
        bool grant)
    {
        if (!IsAllowedRole(role)) return false;
        if (IsDesignatedAdminAccount(email))
        {
            return emailVerified && role == Admin && grant;
        }

        return role != Admin || !grant;
    }

    public static bool IsAuthorizationVersionCurrent(long currentVersion, string? tokenVersion) =>
        long.TryParse(tokenVersion, out var parsedVersion) && currentVersion == parsedVersion;

    public static IReadOnlyList<string> ChangeAssignment(
        User user,
        string assignmentType,
        string assignmentValue,
        bool grant)
    {
        if (assignmentType == "role" && grant)
        {
            if (!IsAllowedRole(assignmentValue))
            {
                throw new ArgumentException("Atribuição de autorização inválida.", nameof(assignmentValue));
            }

            if (user.Roles.Contains(assignmentValue, StringComparer.Ordinal))
            {
                throw new InvalidOperationException("A atribuição já existe.");
            }

            return [assignmentValue];
        }

        if (assignmentType == "role" && !grant)
        {
            if (!IsAllowedRole(assignmentValue))
            {
                throw new ArgumentException("Atribuição de autorização inválida.", nameof(assignmentValue));
            }
            if (!user.Roles.Contains(assignmentValue, StringComparer.Ordinal))
            {
                throw new InvalidOperationException("A atribuição não existe.");
            }

            var remainingRoles = user.Roles
                .Where(role => !string.Equals(role, assignmentValue, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            return remainingRoles.Length == 0
                ? [Collaborator]
                : remainingRoles;
        }

        var (currentAssignments, isAllowed) = assignmentType switch
        {
            "role" => (user.Roles ?? [], IsAllowedRole(assignmentValue)),
            "permission" => (user.Permissions ?? [], IsAllowedPermission(assignmentValue)),
            _ => ([], false)
        };
        if (!isAllowed)
        {
            throw new ArgumentException("Atribuição de autorização inválida.", nameof(assignmentValue));
        }

        var containsAssignment = currentAssignments.Contains(assignmentValue, StringComparer.Ordinal);
        if (containsAssignment == grant)
        {
            throw new InvalidOperationException(grant
                ? "A atribuição já existe."
                : "A atribuição não existe.");
        }

        return grant
            ? currentAssignments.Append(assignmentValue).Distinct(StringComparer.Ordinal).ToArray()
            : currentAssignments.Where(value => !string.Equals(value, assignmentValue, StringComparison.Ordinal)).ToArray();
    }

    public static bool CanManageRole(IEnumerable<string> operatorRoles, string role) =>
        operatorRoles.Contains(Admin, StringComparer.Ordinal) ||
        (operatorRoles.Contains(HrAdmin, StringComparer.Ordinal) &&
         role is Hr or Collaborator);

    public static bool CanManagePermission(IEnumerable<string> operatorRoles, string permission) =>
        IsAllowedPermission(permission) &&
        (operatorRoles.Contains(Admin, StringComparer.Ordinal) ||
         (operatorRoles.Contains(HrAdmin, StringComparer.Ordinal) &&
          HrAdminManageablePermissions.Contains(permission)));

    public static bool CanAssignPermissionToTarget(
        IEnumerable<string> operatorRoles,
        IEnumerable<string> targetRoles,
        string permission)
    {
        if (!CanManagePermission(operatorRoles, permission)) return false;
        var roleSet = targetRoles.ToHashSet(StringComparer.Ordinal);

        if (permission is DeleteCases or DeleteAttachments)
        {
            return operatorRoles.Contains(Admin, StringComparer.Ordinal) &&
                   roleSet.Contains(Admin);
        }

        if (permission is ReadAllCases or ManageCaseStatus or ManageCasePriority or AssignCases)
        {
            return roleSet.Contains(Hr) || roleSet.Contains(HrAdmin) || roleSet.Contains(Admin);
        }

        return true;
    }

    public static bool CanManageTarget(
        IEnumerable<string> operatorRoles,
        IEnumerable<string> targetRoles)
    {
        if (operatorRoles.Contains(Admin, StringComparer.Ordinal)) return true;

        var targetRoleSet = targetRoles.ToHashSet(StringComparer.Ordinal);
        return operatorRoles.Contains(HrAdmin, StringComparer.Ordinal) &&
               !targetRoleSet.Contains(Admin) &&
               !targetRoleSet.Contains(HrAdmin);
    }

    public static bool CanModifyTarget(
        IEnumerable<string> operatorRoles,
        string operatorUserId,
        string targetUserId,
        IEnumerable<string> targetRoles) =>
        !string.Equals(operatorUserId, targetUserId, StringComparison.Ordinal) &&
        CanManageTarget(operatorRoles, targetRoles);

    public static IReadOnlyList<string> GetEffectivePermissions(
        IEnumerable<string> roles,
        IEnumerable<string> assignedPermissions)
    {
        var effective = new HashSet<string>(assignedPermissions, StringComparer.Ordinal);

        if (roles.Contains(Collaborator, StringComparer.Ordinal))
        {
            effective.UnionWith(CollaboratorPermissions);
        }

        if (roles.Contains(Hr, StringComparer.Ordinal) ||
            roles.Contains(HrAdmin, StringComparer.Ordinal))
        {
            effective.UnionWith(HrAdminManageablePermissions);
        }

        if (roles.Contains(Admin, StringComparer.Ordinal))
        {
            effective.UnionWith(AllowedPermissions);
        }

        return effective.Order(StringComparer.Ordinal).ToArray();
    }

    public static string GetPrimaryRole(IEnumerable<string> roles)
    {
        var roleSet = roles.ToHashSet(StringComparer.Ordinal);
        if (roleSet.Contains(Admin)) return Admin;
        if (roleSet.Contains(HrAdmin)) return HrAdmin;
        if (roleSet.Contains(Hr)) return Hr;
        return Collaborator;
    }

    public static bool HasRole(System.Security.Claims.ClaimsPrincipal user, string role) =>
        user.FindAll(System.Security.Claims.ClaimTypes.Role)
            .Any(claim => string.Equals(claim.Value, role, StringComparison.Ordinal));

    public static bool HasPermission(System.Security.Claims.ClaimsPrincipal user, string permission) =>
        user.HasClaim(PermissionClaimType, permission);
}
