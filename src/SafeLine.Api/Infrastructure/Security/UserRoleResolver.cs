namespace SafeLine.Api.Infrastructure.Security;

public static class UserRoleResolver
{
    public static string Resolve(
        IConfiguration configuration,
        string? email,
        bool emailVerified,
        bool isDevelopment)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "User";
        }

        var normalizedEmail = email.Trim();

        if (isDevelopment)
        {
            if (IsAuthorizedEmail(configuration, "HrManagerSettings:AuthorizedEmails", normalizedEmail))
            {
                return "HR_MANAGER";
            }

            return normalizedEmail.EndsWith("@lobios.com.br", StringComparison.OrdinalIgnoreCase)
                ? "HR"
                : "User";
        }

        if (!emailVerified)
        {
            return "User";
        }

        if (IsAuthorizedEmail(configuration, "AdminSettings:AuthorizedEmails", normalizedEmail))
        {
            return "Admin";
        }

        if (IsAuthorizedEmail(configuration, "HrManagerSettings:AuthorizedEmails", normalizedEmail))
        {
            return "HR_MANAGER";
        }

        if (IsAuthorizedEmail(configuration, "HrSettings:AuthorizedEmails", normalizedEmail))
        {
            return "HR";
        }

        return "User";
    }

    public static bool IsPrivilegedEmail(IConfiguration configuration, string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var normalizedEmail = email.Trim();
        return IsAuthorizedEmail(configuration, "HrSettings:AuthorizedEmails", normalizedEmail) ||
               IsAuthorizedEmail(configuration, "HrManagerSettings:AuthorizedEmails", normalizedEmail) ||
               IsAuthorizedEmail(configuration, "AdminSettings:AuthorizedEmails", normalizedEmail);
    }

    private static bool IsAuthorizedEmail(IConfiguration configuration, string section, string email)
    {
        var authorizedEmails = configuration.GetSection(section).Get<string[]>() ?? Array.Empty<string>();
        return authorizedEmails.Any(authorizedEmail =>
            !string.IsNullOrWhiteSpace(authorizedEmail) &&
            string.Equals(authorizedEmail.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
