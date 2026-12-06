using Reportes.Data;

namespace Reportes.Data.Tests;

// DPAPI only exists on Windows; these run in the Windows build on GitHub and pass trivially here.
public class DpapiPasswordVaultTests
{
    [Fact]
    public void ProtectsAndRecoversThePassword()
    {
        if (!OperatingSystem.IsWindows()) return;
        var vault = new DpapiPasswordVault();

        var stored = vault.Protect("s3cr3t")!;

        Assert.DoesNotContain("s3cr3t", stored);
        Assert.Equal("s3cr3t", vault.Unprotect(stored));
    }

    [Fact]
    public void SomethingItDidNotProtectReadsAsNothing()
    {
        if (!OperatingSystem.IsWindows()) return;

        Assert.Null(new DpapiPasswordVault().Unprotect("bm8gZXMgZHBhcGk="));
    }

    [Fact]
    public void ThisMachinesVaultIsDpapiOnlyOnWindows() =>
        Assert.Equal(
            OperatingSystem.IsWindows(), PasswordVault.ForThisMachine() is DpapiPasswordVault);
}
