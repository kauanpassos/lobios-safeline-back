using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Tests;

public class RoleAuthorizationTests
{
    [Fact]
    public void Resolve_UsesHrManagerRole_WhenConfigured()
    {
        var configuration = BuildConfiguration(
            ("HrManagerSettings:AuthorizedEmails:0", "manager@safeline.com"));

        var role = UserRoleResolver.Resolve(configuration, "manager@safeline.com", true, false);

        Assert.Equal("HR_MANAGER", role);
        Assert.True(UserRoleResolver.IsPrivilegedEmail(configuration, "manager@safeline.com"));
    }

    [Fact]
    public void Resolve_PrefersAdminOverHrManagerAndHr()
    {
        var configuration = BuildConfiguration(
            ("AdminSettings:AuthorizedEmails:0", "admin@safeline.com"),
            ("HrManagerSettings:AuthorizedEmails:0", "admin@safeline.com"),
            ("HrSettings:AuthorizedEmails:0", "admin@safeline.com"));

        var role = UserRoleResolver.Resolve(configuration, "admin@safeline.com", true, false);

        Assert.Equal("Admin", role);
    }

    [Fact]
    public void CanReadCaseDetails_AllowsHrManagerWithoutAssignment()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Role, "HR_MANAGER")
        ], "test"));

        var caseItem = new Case
        {
            Id = "case-1",
            UserId = "owner-1",
            AssignedUserIds = ["assignee-1"]
        };

        Assert.True(CaseAuthorizationHelper.CanReadCaseDetails(principal, caseItem));
        Assert.True(CaseAuthorizationHelper.CanAccessCaseInteractions(principal, caseItem));
    }

    [Fact]
    public void CanReadCaseDetails_RestrictsHrToAssignedCasesOnly()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Role, "HR")
        ], "test"));

        var caseItem = new Case
        {
            Id = "case-2",
            UserId = "owner-2",
            AssignedUserIds = ["assignee-1"]
        };

        var userClaim = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "assignee-1"),
            new Claim(ClaimTypes.Role, "HR")
        ], "test"));

        Assert.False(CaseAuthorizationHelper.CanReadCaseDetails(principal, caseItem));
        Assert.True(CaseAuthorizationHelper.CanReadCaseDetails(userClaim, caseItem));
    }

    [Fact]
    public void CanViewCasePriority_AllowsHrManagerRole()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Role, "HR_MANAGER")
        ], "test"));

        Assert.True(CaseAuthorizationHelper.CanViewCasePriority(principal));
    }

    private static IConfiguration BuildConfiguration(params (string Key, string Value)[] values)
    {
        var configValues = new Dictionary<string, string?>();

        foreach (var (key, value) in values)
        {
            configValues[key] = value;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();
    }
}
