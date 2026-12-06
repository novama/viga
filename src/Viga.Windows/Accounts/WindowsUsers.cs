using System.DirectoryServices.AccountManagement;
using System.Security.Principal;

namespace Viga.Windows.Accounts;

/// <summary>
///     The Windows account the process runs as: its identity, its groups, and what the directory holds about it.
/// </summary>
/// <remarks>
///     <see cref="ReadCurrent" /> and <see cref="ReadCurrentGroups" /> work from the process token. Translating the names
///     of domain groups asks a domain controller; <see cref="ReadCurrentFromDirectory" /> always asks the directory
///     (the domain, or the machine for a local account).
/// </remarks>
public static class WindowsUsers
{
    /// <summary>
    ///     Reads the account the process runs as.
    /// </summary>
    /// <returns>The account's identity.</returns>
    public static WindowsUserInfo ReadCurrent()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return FromIdentity(identity.User?.Value ?? string.Empty, identity.Name, Environment.MachineName);
    }

    /// <summary>
    ///     Reads the names of the groups of the account the process runs as, from its token: local and domain groups,
    ///     including those the account belongs to through other groups.
    /// </summary>
    /// <returns>The group names, such as <c>BUILTIN\Users</c> and <c>CONTOSO\Sales</c>, sorted; groups whose name cannot
    ///     be found are left out.</returns>
    public static IReadOnlyList<string> ReadCurrentGroups()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.Groups is { } groups
            ? groups.Translate(typeof(NTAccount), forceSuccess: false)
                .OfType<NTAccount>()
                .Select(account => account.Value)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray()
            : [];
    }

    /// <summary>
    ///     Reads what the directory holds about the account the process runs as: the domain for a domain account, the
    ///     machine for a local one.
    /// </summary>
    /// <returns>The names and email address.</returns>
    /// <exception cref="PrincipalServerDownException">The domain controller cannot be reached.</exception>
    /// <exception cref="InvalidOperationException">The directory has no account with the process's identifier.</exception>
    public static DirectoryUserInfo ReadCurrentFromDirectory()
    {
        var user = ReadCurrent();
        using var context = new PrincipalContext(user.IsLocalAccount ? ContextType.Machine : ContextType.Domain);
        using var principal = UserPrincipal.FindByIdentity(context, IdentityType.Sid, user.Sid)
                              ?? throw new InvalidOperationException(
                                  $"The directory has no account with the identifier {user.Sid}.");
        return new DirectoryUserInfo(Blank(principal.DisplayName), Blank(principal.GivenName), Blank(principal.Surname),
            Blank(principal.EmailAddress));
    }

    // name is DOMAIN\user, as WindowsIdentity.Name gives it. The service accounts are told apart by SID because their
    // domain name (NT AUTHORITY) is translated on non-English Windows.
    internal static WindowsUserInfo FromIdentity(string sid, string name, string machineName)
    {
        var separator = name.IndexOf('\\', StringComparison.Ordinal);
        var domain = separator < 0 ? string.Empty : name[..separator];
        var userName = name[(separator + 1)..];
        var isLocal = domain.Length == 0
                      || domain.Equals(machineName, StringComparison.OrdinalIgnoreCase)
                      || ServiceAccountSids.Contains(sid);
        return new WindowsUserInfo(sid, userName, domain, isLocal);
    }

    // LocalSystem, LocalService and NetworkService.
    private static readonly HashSet<string> ServiceAccountSids = new(StringComparer.OrdinalIgnoreCase)
    {
        "S-1-5-18",
        "S-1-5-19",
        "S-1-5-20",
    };

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
