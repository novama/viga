namespace Viga.Windows.Accounts;

/// <summary>
///     The Windows account the process runs as, from its access token.
/// </summary>
/// <param name="Sid">The security identifier, such as <c>S-1-5-21-…-1001</c>.</param>
/// <param name="UserName">The account name without the domain.</param>
/// <param name="Domain">The domain, or the machine name for a local account.</param>
/// <param name="IsLocalAccount">
///     Whether the account belongs to this machine rather than to a domain: an account of the machine, or LocalSystem,
///     LocalService or NetworkService.
/// </param>
public sealed record WindowsUserInfo(string Sid, string UserName, string Domain, bool IsLocalAccount);

/// <summary>
///     What the directory (the domain, or the machine for a local account) holds about an account.
/// </summary>
/// <param name="DisplayName">The full name shown for the account; null when not set.</param>
/// <param name="GivenName">The first name; null when not set (local accounts have none).</param>
/// <param name="Surname">The last name; null when not set (local accounts have none).</param>
/// <param name="EmailAddress">The email address; null when not set (local accounts have none).</param>
public sealed record DirectoryUserInfo(string? DisplayName, string? GivenName, string? Surname, string? EmailAddress);
