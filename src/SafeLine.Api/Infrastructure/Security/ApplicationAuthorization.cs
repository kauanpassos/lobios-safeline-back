using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Security;

public static class ApplicationAuthorization
{
    public const string PermissionClaimType = "permission";
    public const string AuthorizationVersionClaimType = "authorization_version";

    public const string Collaborator = "COLLABORATOR";
    public const string Hr = "HR";
    public const string HrAdmin = "HR_ADMIN";
    public const string HrManager = "HR_MANAGER";
    public const string Admin = "ADMIN";
    public const string DesignatedAdminEmail = "admin@lobios.com.br";
    public const string DevelopmentAdminEmail = "kauansilva16ksp@gmail.com";
    private static readonly HashSet<string> DesignatedAdminEmails =
        [DesignatedAdminEmail, DevelopmentAdminEmail];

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
    public const string ManageUserRoles = "claims.roles.manage";
    public const string ManageUserPermissions = "claims.permissions.manage";

    private static readonly HashSet<string> AllowedRoles =
        [Collaborator, Hr, HrAdmin, HrManager, Admin];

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
        DeleteAttachments,
        ManageUserRoles,
        ManageUserPermissions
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
        UploadAttachments,
        ManageUserRoles,
        ManageUserPermissions
    ];

    private static readonly HashSet<string> HrPermissions =
    [
        ReadAllCases,
        ManageCaseStatus,
        ManageCasePriority,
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

    public static bool IsEligibleCaseAssignee(IEnumerable<string>? roles)
    {
        if (roles is null) return false;
        var roleSet = roles.ToHashSet(StringComparer.Ordinal);
        return (roleSet.Contains(Hr) || roleSet.Contains(HrManager) || roleSet.Contains(HrAdmin)) &&
               !roleSet.Contains(Admin);
    }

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

        return normalizedRoles.Length == 0 ? [Collaborator] : [GetPrimaryRole(normalizedRoles)];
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

        if (assignmentType == "role")
        {
            if (!grant)
            {
                throw new InvalidOperationException("O usuário deve manter pelo menos um papel.");
            }

            if (currentAssignments.Count == 1 &&
                currentAssignments.Contains(assignmentValue, StringComparer.Ordinal))
            {
                throw new InvalidOperationException("A atribuição já existe.");
            }

            // Cargo único por usuário: substitui o cargo anterior, sem acumular papéis
            return [assignmentValue];
        }

        var containsAssignment = currentAssignments.Contains(assignmentValue, StringComparer.Ordinal);
        if (containsAssignment == grant)
        {
            throw new InvalidOperationException(grant
                ? "A atribuição já existe."
                : "A atribuição não existe.");
        }

        if (assignmentType == "permission" && grant &&
            !IsPermissionCompatibleWithTargetRoles(assignmentValue, user.Roles ?? []))
        {
            throw new InvalidOperationException($"A permissão '{assignmentValue}' é incompatível com o cargo do usuário.");
        }

        return grant
            ? currentAssignments.Append(assignmentValue).Distinct(StringComparer.Ordinal).ToArray()
            : currentAssignments.Where(value => !string.Equals(value, assignmentValue, StringComparison.Ordinal)).ToArray();
    }

    public static bool IsPermissionCompatibleWithTargetRoles(
        string permission,
        IEnumerable<string> targetRoles)
    {
        if (!IsAllowedPermission(permission)) return false;

        // Claims administrativas de gestão de acessos nunca são concedidas individualmente (apenas via cargo)
        if (permission is ManageUserRoles or ManageUserPermissions) return false;

        var roleSet = targetRoles.ToHashSet(StringComparer.Ordinal);

        // Exclusão de casos e anexos: exclusiva do Administrador
        if (permission is DeleteCases or DeleteAttachments)
        {
            return roleSet.Contains(Admin);
        }

        // Gestão e distribuição operacional de casos: exclusiva de RH / Gerente de RH / Admin
        if (permission is ReadAllCases or ManageCaseStatus or ManageCasePriority or AssignCases)
        {
            return roleSet.Contains(Hr) ||
                   roleSet.Contains(HrAdmin) ||
                   roleSet.Contains(HrManager) ||
                   roleSet.Contains(Admin);
        }

        // Demais permissões operacionais (mensagens, leitura/envio de anexos): compatíveis com qualquer papel
        return true;
    }

    public static IReadOnlyList<string> SanitizePermissionsForRoles(
        IEnumerable<string> permissions,
        IEnumerable<string> roles)
    {
        var roleList = roles.ToList();
        return permissions
            .Where(p => IsPermissionCompatibleWithTargetRoles(p, roleList))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    public static bool CanManageRole(IEnumerable<string> operatorRoles, string role) =>
        operatorRoles.Contains(Admin, StringComparer.Ordinal) ||
        ((operatorRoles.Contains(HrAdmin, StringComparer.Ordinal) ||
          operatorRoles.Contains(HrManager, StringComparer.Ordinal)) &&
         role is Hr or Collaborator);

    public static bool CanManagePermission(IEnumerable<string> operatorRoles, string permission) =>
        IsAllowedPermission(permission) &&
        (operatorRoles.Contains(Admin, StringComparer.Ordinal) ||
         ((operatorRoles.Contains(HrAdmin, StringComparer.Ordinal) ||
           operatorRoles.Contains(HrManager, StringComparer.Ordinal)) &&
          HrAdminManageablePermissions.Contains(permission)));

    public static bool CanAssignPermissionToTarget(
        IEnumerable<string> operatorRoles,
        IEnumerable<string> targetRoles,
        string permission)
    {
        if (!CanManagePermission(operatorRoles, permission)) return false;
        if (!IsPermissionCompatibleWithTargetRoles(permission, targetRoles)) return false;

        if (permission is DeleteCases or DeleteAttachments)
        {
            return operatorRoles.Contains(Admin, StringComparer.Ordinal);
        }

        return true;
    }

    public static bool CanManageTarget(
        IEnumerable<string> operatorRoles,
        IEnumerable<string> targetRoles)
    {
        if (operatorRoles.Contains(Admin, StringComparer.Ordinal)) return true;

        var targetRoleSet = targetRoles.ToHashSet(StringComparer.Ordinal);
        return (operatorRoles.Contains(HrAdmin, StringComparer.Ordinal) ||
                operatorRoles.Contains(HrManager, StringComparer.Ordinal)) &&
               !targetRoleSet.Contains(Admin) &&
               !targetRoleSet.Contains(HrAdmin) &&
               !targetRoleSet.Contains(HrManager);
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
        var roleList = roles.ToList();
        var effective = new HashSet<string>(StringComparer.Ordinal);

        // Defesa em profundidade: só incorpora atribuições explícitas compatíveis com o cargo ativo
        foreach (var p in assignedPermissions)
        {
            if (IsPermissionCompatibleWithTargetRoles(p, roleList))
            {
                effective.Add(p);
            }
        }

        if (roleList.Contains(Collaborator, StringComparer.Ordinal))
        {
            effective.UnionWith(CollaboratorPermissions);
        }

        if (roleList.Contains(Hr, StringComparer.Ordinal))
        {
            effective.UnionWith(HrPermissions);
        }

        if (roleList.Contains(HrAdmin, StringComparer.Ordinal) ||
            roleList.Contains(HrManager, StringComparer.Ordinal))
        {
            effective.UnionWith(HrAdminManageablePermissions);
        }

        if (roleList.Contains(Admin, StringComparer.Ordinal))
        {
            effective.UnionWith(AllowedPermissions);
        }

        return effective.Order(StringComparer.Ordinal).ToArray();
    }

    public static string GetPrimaryRole(IEnumerable<string> roles)
    {
        var roleSet = roles.ToHashSet(StringComparer.Ordinal);
        if (roleSet.Contains(Admin)) return Admin;
        if (roleSet.Contains(HrManager)) return HrManager;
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
