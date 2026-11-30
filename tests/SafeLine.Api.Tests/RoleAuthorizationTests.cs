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
                     ApplicationAuthorization.DevelopmentAdminEmail,
                     ApplicationAuthorization.AbelAdminEmail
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
            [ApplicationAuthorization.Collaborator],
            ApplicationAuthorization.NormalizeRolesForAccount(
                ApplicationAuthorization.AbelAdminEmail,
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
        Assert.False(ApplicationAuthorization.CanAssignRoleToAccount(
            ApplicationAuthorization.AbelAdminEmail,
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
        Assert.Contains(
            new JwtSecurityTokenHandler().ReadJwtToken(token).Claims,
            claim => claim.Type == "role" && claim.Value == ApplicationAuthorization.Admin);

        user.Email = ApplicationAuthorization.AbelAdminEmail;
        user.EmailVerified = false;
        Assert.Throws<InvalidOperationException>(() =>
            new TokenService(BuildTokenConfiguration()).GenerateToken(user));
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
                user, "role", ApplicationAuthorization.Hr, false));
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
    public void UnverifiedAccountCanReceiveHrRole()
    {
        var user = new User
        {
            Id = "unverified-hr",
            Email = "kauanshadow9@gmail.com",
            EmailVerified = false,
            Roles = [ApplicationAuthorization.Collaborator],
            AuthorizationVersion = 2
        };

        user.Roles = ApplicationAuthorization.ChangeAssignment(
            user,
            "role",
            ApplicationAuthorization.Hr,
            true).ToList();

        var token = new TokenService(BuildTokenConfiguration()).GenerateToken(user);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToArray();

        Assert.Contains(claims, claim =>
            claim.Type == "role" && claim.Value == ApplicationAuthorization.Hr);
        Assert.Contains(claims, claim =>
            claim.Type == ApplicationAuthorization.PermissionClaimType &&
            claim.Value == ApplicationAuthorization.ReadAllCases);
        Assert.DoesNotContain(claims, claim =>
            claim.Type == "role" && claim.Value == ApplicationAuthorization.Admin);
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
