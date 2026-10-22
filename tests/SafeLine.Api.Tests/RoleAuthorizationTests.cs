using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Tests;

public class RoleAuthorizationTests
{
    [Fact]
    public void TokenUsesPersistedRolesAndPermissions_NotEmailDomain()
    {
        var user = new User
        {
            Id = "user-1",
            Email = "employee@lobios.com.br",
            Roles = [ApplicationAuthorization.Collaborator],
            Permissions = [],
            AuthorizationVersion = 3
        };

        var token = new TokenService(BuildTokenConfiguration()).GenerateToken(user);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToArray();

        Assert.Equal(
            [ApplicationAuthorization.Collaborator],
            claims.Where(claim => claim.Type == "role").Select(claim => claim.Value));
        Assert.DoesNotContain(claims, claim => claim.Type == "role" && claim.Value == ApplicationAuthorization.Hr);
        Assert.Contains(claims, claim =>
            claim.Type == ApplicationAuthorization.AuthorizationVersionClaimType && claim.Value == "3");
    }

    [Fact]
    public void AdminRoleIsExclusiveToVerifiedDesignatedAccount()
    {
        foreach (var adminEmail in new[]
                 {
                     ApplicationAuthorization.DesignatedAdminEmail,
                     ApplicationAuthorization.DevelopmentAdminEmail
                 })
        {
            Assert.Equal(
                [ApplicationAuthorization.Admin],
                ApplicationAuthorization.NormalizeRolesForAccount(
                    adminEmail.ToUpperInvariant(),
                    [ApplicationAuthorization.Collaborator],
                    emailVerified: true));
        }

        Assert.Equal(
            [ApplicationAuthorization.Collaborator],
            ApplicationAuthorization.NormalizeRolesForAccount(
                ApplicationAuthorization.DesignatedAdminEmail,
                [ApplicationAuthorization.Admin],
                emailVerified: false));
        Assert.Equal(
            [ApplicationAuthorization.Hr],
            ApplicationAuthorization.NormalizeRolesForAccount(
                "staff@example.test",
                [ApplicationAuthorization.Hr, ApplicationAuthorization.Admin],
                emailVerified: true));

        Assert.True(ApplicationAuthorization.CanAssignRoleToAccount(
            ApplicationAuthorization.DesignatedAdminEmail,
            true,
            ApplicationAuthorization.Admin,
            grant: true));
        Assert.False(ApplicationAuthorization.CanAssignRoleToAccount(
            ApplicationAuthorization.DesignatedAdminEmail,
            true,
            ApplicationAuthorization.Admin,
            grant: false));
        Assert.True(ApplicationAuthorization.CanAssignRoleToAccount(
            ApplicationAuthorization.DevelopmentAdminEmail,
            true,
            ApplicationAuthorization.Admin,
            grant: true));
        Assert.False(ApplicationAuthorization.CanAssignRoleToAccount(
            "another@example.test",
            true,
            ApplicationAuthorization.Admin,
            grant: true));
        Assert.True(ApplicationAuthorization.CanAssignRoleToAccount(
            "another@example.test",
            true,
            ApplicationAuthorization.Admin,
            grant: false));
        Assert.False(ApplicationAuthorization.CanAssignRoleToAccount(
            ApplicationAuthorization.DesignatedAdminEmail,
            false,
            ApplicationAuthorization.Admin,
            grant: true));
    }

    [Fact]
    public void TokenServiceRejectsAdminRoleForOtherAccounts()
    {
        var user = new User
        {
            Id = "other-admin",
            Email = "another@example.test",
            Roles = [ApplicationAuthorization.Admin],
            EmailVerified = true,
            AuthorizationVersion = 1
        };

        Assert.Throws<InvalidOperationException>(() =>
            new TokenService(BuildTokenConfiguration()).GenerateToken(user));
        user.Email = ApplicationAuthorization.DesignatedAdminEmail;
        user.EmailVerified = false;
        Assert.Throws<InvalidOperationException>(() =>
            new TokenService(BuildTokenConfiguration()).GenerateToken(user));

        user.Email = ApplicationAuthorization.DevelopmentAdminEmail;
        user.EmailVerified = true;
        var token = new TokenService(BuildTokenConfiguration()).GenerateToken(user);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToArray();
        Assert.Contains(
            claims,
            claim => claim.Type == "role" && claim.Value == ApplicationAuthorization.Admin);
        Assert.Contains(
            claims,
            claim => claim.Type == ApplicationAuthorization.PermissionClaimType &&
                     claim.Value == ApplicationAuthorization.ManageUserRoles);
        Assert.Contains(
            claims,
            claim => claim.Type == ApplicationAuthorization.PermissionClaimType &&
                     claim.Value == ApplicationAuthorization.ManageUserPermissions);
    }

    [Fact]
    public void TokenResolvesEffectivePermissionsFromPersistedRolesAndAssignments()
    {
        var user = new User
        {
            Id = "hr-1",
            Email = "hr@example.test",
            Roles = [ApplicationAuthorization.Hr],
            Permissions = [ApplicationAuthorization.ReadMessages, ApplicationAuthorization.ReadMessages],
            AuthorizationVersion = 1
        };

        var claims = new JwtSecurityTokenHandler()
            .ReadJwtToken(new TokenService(BuildTokenConfiguration()).GenerateToken(user))
            .Claims.ToArray();

        Assert.Contains(claims, claim =>
            claim.Type == "role" && claim.Value == ApplicationAuthorization.Hr);
        Assert.Contains(claims, claim =>
            claim.Type == ApplicationAuthorization.PermissionClaimType &&
            claim.Value == ApplicationAuthorization.ReadAllCases);
        Assert.Equal(1, claims.Count(claim =>
            claim.Type == ApplicationAuthorization.PermissionClaimType &&
            claim.Value == ApplicationAuthorization.ReadMessages));

        // HR does NOT get claims management permissions (those are HR_MANAGER/HR_ADMIN only)
        var hrEffective = ApplicationAuthorization.GetEffectivePermissions([ApplicationAuthorization.Hr], []);
        Assert.DoesNotContain(ApplicationAuthorization.ManageUserRoles, hrEffective);
        Assert.DoesNotContain(ApplicationAuthorization.ManageUserPermissions, hrEffective);

        // HR_MANAGER DOES get claims management permissions
        var hrManagerEffective = ApplicationAuthorization.GetEffectivePermissions([ApplicationAuthorization.HrManager], []);
        Assert.Contains(ApplicationAuthorization.ManageUserRoles, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ManageUserPermissions, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ReadAllCases, hrManagerEffective);
    }

    [Fact]
    public void HrAdminCannotManageAdminRolesOrDestructivePermissions()
    {
        string[] hrAdminRoles = [ApplicationAuthorization.HrAdmin];

        Assert.True(ApplicationAuthorization.CanManageRole(hrAdminRoles, ApplicationAuthorization.Hr));
        Assert.True(ApplicationAuthorization.CanManageRole(hrAdminRoles, ApplicationAuthorization.Collaborator));
        Assert.False(ApplicationAuthorization.CanManageRole(hrAdminRoles, ApplicationAuthorization.HrAdmin));
        Assert.False(ApplicationAuthorization.CanManageRole(hrAdminRoles, ApplicationAuthorization.Admin));
        Assert.False(ApplicationAuthorization.CanManagePermission(hrAdminRoles, ApplicationAuthorization.DeleteCases));
        Assert.False(ApplicationAuthorization.CanAssignPermissionToTarget(
            hrAdminRoles,
            [ApplicationAuthorization.Collaborator],
            ApplicationAuthorization.ReadAllCases));
        Assert.False(ApplicationAuthorization.CanManageTarget(
            hrAdminRoles, [ApplicationAuthorization.Admin]));
        Assert.True(ApplicationAuthorization.CanManageTarget(
            hrAdminRoles, [ApplicationAuthorization.Hr]));
        Assert.False(ApplicationAuthorization.CanManageTarget(
            hrAdminRoles, [ApplicationAuthorization.HrAdmin]));
        Assert.False(ApplicationAuthorization.CanModifyTarget(
            [ApplicationAuthorization.Admin],
            "admin-1",
            "admin-1",
            [ApplicationAuthorization.Admin]));
    }

    [Fact]
    public void AdminCanManageAllowedRolesButCannotSelfElevateAtEndpointPolicy()
    {
        string[] adminRoles = [ApplicationAuthorization.Admin];
        Assert.True(ApplicationAuthorization.CanManageRole(adminRoles, ApplicationAuthorization.Admin));
        Assert.True(ApplicationAuthorization.CanManagePermission(adminRoles, ApplicationAuthorization.DeleteCases));
        var adminPermissions = ApplicationAuthorization.GetEffectivePermissions(adminRoles, []);
        Assert.Contains(ApplicationAuthorization.ManageUserRoles, adminPermissions);
        Assert.Contains(ApplicationAuthorization.ManageUserPermissions, adminPermissions);
        Assert.Contains(ApplicationAuthorization.ManageUserRoles, ApplicationAuthorization.GetEffectivePermissions(
            [ApplicationAuthorization.HrAdmin], []));
        Assert.Contains(ApplicationAuthorization.ManageUserPermissions, ApplicationAuthorization.GetEffectivePermissions(
            [ApplicationAuthorization.HrAdmin], []));
        Assert.False(ApplicationAuthorization.CanAssignPermissionToTarget(
            adminRoles,
            [ApplicationAuthorization.Collaborator],
            ApplicationAuthorization.ManageUserRoles));
    }

    [Fact]
    public void AssignmentCanBeGrantedAndRevokedWithoutDuplicates()
    {
        var user = new User
        {
            Roles = [ApplicationAuthorization.Collaborator],
            Permissions = []
        };

        var rolesWithHr = ApplicationAuthorization.ChangeAssignment(
            user, "role", ApplicationAuthorization.Hr, true);
        Assert.Equal(
            [ApplicationAuthorization.Hr],
            rolesWithHr);

        var permissionsWithRead = ApplicationAuthorization.ChangeAssignment(
            user, "permission", ApplicationAuthorization.ReadMessages, true);
        Assert.Equal([ApplicationAuthorization.ReadMessages], permissionsWithRead);

        user.Roles = rolesWithHr.ToList();
        user.Permissions = permissionsWithRead.ToList();
        Assert.Equal(
            [ApplicationAuthorization.Collaborator],
            ApplicationAuthorization.ChangeAssignment(
                user, "role", ApplicationAuthorization.Collaborator, true));
        Assert.Empty(ApplicationAuthorization.ChangeAssignment(
            user, "permission", ApplicationAuthorization.ReadMessages, false));
        Assert.Throws<InvalidOperationException>(() =>
            ApplicationAuthorization.ChangeAssignment(
                user, "role", ApplicationAuthorization.Hr, true));
        Assert.Throws<ArgumentException>(() =>
            ApplicationAuthorization.ChangeAssignment(user, "role", "SUPER_ADMIN", true));
    }

    [Fact]
    public void AuthorizationVersionRejectsPreviouslyIssuedTokensAfterChange()
    {
        Assert.True(ApplicationAuthorization.IsAuthorizationVersionCurrent(8, "8"));
        Assert.False(ApplicationAuthorization.IsAuthorizationVersionCurrent(9, "8"));
        Assert.False(ApplicationAuthorization.IsAuthorizationVersionCurrent(9, null));
        Assert.False(ApplicationAuthorization.IsAuthorizationVersionCurrent(9, "invalid"));
    }

    [Fact]
    public void CollaboratorCanReadOnlyOwnedCasesAndInteractions()
    {
        var principal = CreatePrincipal("collaborator-1", ApplicationAuthorization.Collaborator);
        var ownCase = new Case { Id = "case-own", UserId = "collaborator-1" };
        var otherCase = new Case { Id = "case-other", UserId = "collaborator-2" };

        Assert.True(CaseAuthorizationHelper.CanReadCaseDetails(principal, ownCase));
        Assert.True(CaseAuthorizationHelper.CanAccessCaseInteractions(principal, ownCase));
        Assert.True(CaseAuthorizationHelper.CanWriteCaseInteractions(principal, ownCase));
        Assert.False(CaseAuthorizationHelper.CanReadCaseDetails(principal, otherCase));
        Assert.False(CaseAuthorizationHelper.CanAccessCaseInteractions(principal, otherCase));
    }

    [Theory]
    [InlineData(ApplicationAuthorization.Hr)]
    [InlineData(ApplicationAuthorization.HrAdmin)]
    [InlineData(ApplicationAuthorization.Admin)]
    public void ManagementRolesCanReadUnassignedCasesAndMessages(string role)
    {
        var principal = CreatePrincipal("staff-1", role);
        var caseItem = new Case
        {
            Id = "case-1",
            UserId = "collaborator-1",
            AssignedUserIds = ["someone-else"]
        };

        Assert.True(CaseAuthorizationHelper.CanReadCaseDetails(principal, caseItem));
        Assert.True(CaseAuthorizationHelper.CanAccessCaseInteractions(principal, caseItem));
    }

    [Fact]
    public void HrManagerHasCaseAssignmentAndClaimsManagement_WhileHrDoesNot()
    {
        var hrEffective = ApplicationAuthorization.GetEffectivePermissions([ApplicationAuthorization.Hr], []);
        var hrManagerEffective = ApplicationAuthorization.GetEffectivePermissions([ApplicationAuthorization.HrManager], []);

        // HR can investigate and manage status/priority, but CANNOT assign cases or manage claims
        Assert.Contains(ApplicationAuthorization.ReadAllCases, hrEffective);
        Assert.Contains(ApplicationAuthorization.ManageCaseStatus, hrEffective);
        Assert.Contains(ApplicationAuthorization.ManageCasePriority, hrEffective);
        Assert.DoesNotContain(ApplicationAuthorization.AssignCases, hrEffective);
        Assert.DoesNotContain(ApplicationAuthorization.ManageUserRoles, hrEffective);
        Assert.DoesNotContain(ApplicationAuthorization.ManageUserPermissions, hrEffective);

        // HR_MANAGER CAN assign cases and manage claims within authorized scope
        Assert.Contains(ApplicationAuthorization.AssignCases, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ManageUserRoles, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ManageUserPermissions, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ReadAllCases, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ManageCaseStatus, hrManagerEffective);
        Assert.Contains(ApplicationAuthorization.ManageCasePriority, hrManagerEffective);

        // HR_MANAGER cannot delete cases or attachments (exclusive to ADMIN)
        Assert.DoesNotContain(ApplicationAuthorization.DeleteCases, hrManagerEffective);
        Assert.DoesNotContain(ApplicationAuthorization.DeleteAttachments, hrManagerEffective);
    }

    [Fact]
    public void RoleDemotionSanitizesIncompatiblePermissionsAndExcludesThemFromJwt()
    {
        var permissionsBeforeDemotion = new[]
        {
            ApplicationAuthorization.ReadAllCases,
            ApplicationAuthorization.AssignCases,
            ApplicationAuthorization.ReadMessages
        };

        // 1. SanitizePermissionsForRoles removes case management permissions for COLLABORATOR
        var sanitized = ApplicationAuthorization.SanitizePermissionsForRoles(
            permissionsBeforeDemotion,
            [ApplicationAuthorization.Collaborator]);

        Assert.DoesNotContain(ApplicationAuthorization.ReadAllCases, sanitized);
        Assert.DoesNotContain(ApplicationAuthorization.AssignCases, sanitized);
        Assert.Contains(ApplicationAuthorization.ReadMessages, sanitized);

        // 2. Defense in depth: GetEffectivePermissions ignores incompatible residual permissions
        var effective = ApplicationAuthorization.GetEffectivePermissions(
            [ApplicationAuthorization.Collaborator],
            permissionsBeforeDemotion);

        Assert.DoesNotContain(ApplicationAuthorization.ReadAllCases, effective);
        Assert.DoesNotContain(ApplicationAuthorization.AssignCases, effective);
        Assert.Contains(ApplicationAuthorization.ReadMessages, effective);

        // 3. JWT generated for demoted user with residual DB permissions NEVER contains incompatible claims
        var user = new User
        {
            Id = "demoted-user",
            Email = "demoted@example.test",
            Roles = [ApplicationAuthorization.Collaborator],
            Permissions = permissionsBeforeDemotion.ToList(),
            AuthorizationVersion = 2
        };

        var token = new TokenService(BuildTokenConfiguration()).GenerateToken(user);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToArray();

        var permissionClaims = claims
            .Where(c => c.Type == ApplicationAuthorization.PermissionClaimType)
            .Select(c => c.Value)
            .ToArray();

        Assert.DoesNotContain(ApplicationAuthorization.ReadAllCases, permissionClaims);
        Assert.DoesNotContain(ApplicationAuthorization.AssignCases, permissionClaims);
        Assert.Contains(ApplicationAuthorization.ReadMessages, permissionClaims);
    }

    [Fact]
    public void IsEligibleCaseAssigneeRejectsCollaboratorAndAdmin()
    {
        Assert.True(ApplicationAuthorization.IsEligibleCaseAssignee([ApplicationAuthorization.Hr]));
        Assert.True(ApplicationAuthorization.IsEligibleCaseAssignee([ApplicationAuthorization.HrManager]));
        Assert.True(ApplicationAuthorization.IsEligibleCaseAssignee([ApplicationAuthorization.HrAdmin]));

        // Collaborators and Admins cannot be assigned as case agents
        Assert.False(ApplicationAuthorization.IsEligibleCaseAssignee([ApplicationAuthorization.Collaborator]));
        Assert.False(ApplicationAuthorization.IsEligibleCaseAssignee([ApplicationAuthorization.Admin]));
        Assert.False(ApplicationAuthorization.IsEligibleCaseAssignee([]));
        Assert.False(ApplicationAuthorization.IsEligibleCaseAssignee(null));
    }

    [Fact]
    public void ChangeAssignmentRejectsIncompatiblePermissions()
    {
        var collaboratorUser = new User
        {
            Id = "collab-1",
            Email = "collab@example.test",
            Roles = [ApplicationAuthorization.Collaborator],
            Permissions = []
        };

        // Collaborator cannot be assigned case management or admin claims
        Assert.Throws<InvalidOperationException>(() =>
            ApplicationAuthorization.ChangeAssignment(
                collaboratorUser, "permission", ApplicationAuthorization.ReadAllCases, true));

        Assert.Throws<InvalidOperationException>(() =>
            ApplicationAuthorization.ChangeAssignment(
                collaboratorUser, "permission", ApplicationAuthorization.AssignCases, true));

        Assert.Throws<InvalidOperationException>(() =>
            ApplicationAuthorization.ChangeAssignment(
                collaboratorUser, "permission", ApplicationAuthorization.ManageUserRoles, true));

        Assert.Throws<InvalidOperationException>(() =>
            ApplicationAuthorization.ChangeAssignment(
                collaboratorUser, "permission", ApplicationAuthorization.DeleteCases, true));

        // Permissões compatíveis (mensageria/anexos) são aceitas
        var updated = ApplicationAuthorization.ChangeAssignment(
            collaboratorUser, "permission", ApplicationAuthorization.ReadMessages, true);
        Assert.Contains(ApplicationAuthorization.ReadMessages, updated);
    }

    [Fact]
    public void HrManagerScopeIsRestrictedToHrAndCollaboratorTargets()
    {
        string[] hrManagerRoles = [ApplicationAuthorization.HrManager];

        Assert.True(ApplicationAuthorization.CanManageRole(hrManagerRoles, ApplicationAuthorization.Hr));
        Assert.True(ApplicationAuthorization.CanManageRole(hrManagerRoles, ApplicationAuthorization.Collaborator));
        Assert.False(ApplicationAuthorization.CanManageRole(hrManagerRoles, ApplicationAuthorization.HrManager));
        Assert.False(ApplicationAuthorization.CanManageRole(hrManagerRoles, ApplicationAuthorization.HrAdmin));
        Assert.False(ApplicationAuthorization.CanManageRole(hrManagerRoles, ApplicationAuthorization.Admin));

        Assert.True(ApplicationAuthorization.CanManageTarget(hrManagerRoles, [ApplicationAuthorization.Hr]));
        Assert.True(ApplicationAuthorization.CanManageTarget(hrManagerRoles, [ApplicationAuthorization.Collaborator]));
        Assert.False(ApplicationAuthorization.CanManageTarget(hrManagerRoles, [ApplicationAuthorization.HrManager]));
        Assert.False(ApplicationAuthorization.CanManageTarget(hrManagerRoles, [ApplicationAuthorization.Admin]));
    }

    private static ClaimsPrincipal CreatePrincipal(string userId, string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role)
        };
        claims.AddRange(ApplicationAuthorization.GetEffectivePermissions([role], [])
            .Select(permission => new Claim(ApplicationAuthorization.PermissionClaimType, permission)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static IConfiguration BuildTokenConfiguration() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JwtSettings:Secret"] = "SafeLineTestJwtSecretWithMoreThan32Characters!",
                ["JwtSettings:Issuer"] = "SafeLineTests",
                ["JwtSettings:Audience"] = "SafeLineTests",
                ["JwtSettings:ExpirationInMinutes"] = "30"
            })
            .Build();
}
