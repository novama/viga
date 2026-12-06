using Viga.Windows.Accounts;

namespace Viga.Windows.Tests.Accounts;

public class WindowsUsersTests
{
    private const string UserSid = "S-1-5-21-1004336348-1177238915-682003330-1001";

    [Fact]
    public void FromIdentity_SplitsDomainAndUserName()
    {
        WindowsUsers.FromIdentity(UserSid, @"CONTOSO\ana", "PC-01")
            .ShouldBe(new WindowsUserInfo(UserSid, "ana", "CONTOSO", IsLocalAccount: false));
    }

    [Theory]
    [InlineData("PC-01")]
    [InlineData("pc-01")]
    public void FromIdentity_IsLocalWhenTheDomainIsTheMachine(string domain)
    {
        WindowsUsers.FromIdentity(UserSid, $@"{domain}\ana", "PC-01")
            .ShouldBe(new WindowsUserInfo(UserSid, "ana", domain, IsLocalAccount: true));
    }

    [Theory]
    [InlineData("PC-010")]
    [InlineData("PC")]
    public void FromIdentity_IsNotLocalWhenTheDomainIsOnlyLikeTheMachine(string domain)
    {
        WindowsUsers.FromIdentity(UserSid, $@"{domain}\ana", "PC-01").IsLocalAccount.ShouldBeFalse();
    }

    // The Novutils 1.x check (a SID starting with S-1-5-21) took every domain account for a local one.
    [Fact]
    public void FromIdentity_DoesNotTakeADomainAccountForLocalByItsSid()
    {
        WindowsUsers.FromIdentity("S-1-5-21-3623811015-3361044348-30300820-1013", @"CONTOSO\ana", "PC-01")
            .IsLocalAccount.ShouldBeFalse();
    }

    [Theory]
    [InlineData("S-1-5-18", @"NT AUTHORITY\SYSTEM", "SYSTEM")]
    [InlineData("S-1-5-19", @"NT AUTHORITY\LOCAL SERVICE", "LOCAL SERVICE")]
    [InlineData("S-1-5-20", @"NT-AUTORITÄT\NETZWERKDIENST", "NETZWERKDIENST")]
    public void FromIdentity_TakesTheServiceAccountsForLocal(string sid, string name, string userName)
    {
        var user = WindowsUsers.FromIdentity(sid, name, "PC-01");

        user.UserName.ShouldBe(userName);
        user.IsLocalAccount.ShouldBeTrue();
    }

    [Fact]
    public void FromIdentity_TakesANameWithoutDomainForLocal()
    {
        WindowsUsers.FromIdentity(UserSid, "ana", "PC-01")
            .ShouldBe(new WindowsUserInfo(UserSid, "ana", string.Empty, IsLocalAccount: true));
    }
}
