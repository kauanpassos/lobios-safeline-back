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

        if (isDevelopment)
        {
            return email.Trim().EndsWith("@lobios.com.br", StringComparison.OrdinalIgnoreCase)
                ? "HR"
                : "User";
        }

        if (!emailVerified)
        {
            return "User";
        }

        if (IsAuthorizedEmail(configuration, "HrSettings:AuthorizedEmails", email))
        {
            return "HR";
        }

        if (IsAuthorizedEmail(configuration, "AdminSettings:AuthorizedEmails", email))
        {
            return "Admin";
        }

        return "User";
    }

    public static bool IsPrivilegedEmail(IConfiguration configuration, string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        return IsAuthorizedEmail(configuration, "HrSettings:AuthorizedEmails", email) ||
               IsAuthorizedEmail(configuration, "AdminSettings:AuthorizedEmails", email);
    }

    private static bool IsAuthorizedEmail(IConfiguration configuration, string section, string email)
    {
        var authorizedEmails = configuration.GetSection(section).Get<string[]>() ?? Array.Empty<string>();
        return authorizedEmails.Any(authorizedEmail =>
            !string.IsNullOrWhiteSpace(authorizedEmail) &&
            string.Equals(authorizedEmail.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
