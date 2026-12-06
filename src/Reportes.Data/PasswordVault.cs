using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Reportes.Data;

/// <summary>Protects the saved password. Null from Protect means "don't save it".</summary>
public interface IPasswordVault
{
    string? Protect(string password);
    string? Unprotect(string stored);
}

public static class PasswordVault
{
    public static IPasswordVault ForThisMachine() =>
        OperatingSystem.IsWindows() ? new DpapiPasswordVault() : new NoPasswordVault();
}

/// <summary>Where DPAPI doesn't exist (macOS, in development) the password isn't kept.</summary>
public sealed class NoPasswordVault : IPasswordVault
{
    public string? Protect(string password) => null;
    public string? Unprotect(string stored) => null;
}

/// <summary>Windows DPAPI, CurrentUser scope: only this Windows user can decrypt it.</summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiPasswordVault : IPasswordVault
{
    static readonly byte[] Entropy = "ContpaqiReportes"u8.ToArray();

    public string? Protect(string password) =>
        Convert.ToBase64String(ProtectedData.Protect(
            Encoding.UTF8.GetBytes(password), Entropy, DataProtectionScope.CurrentUser));

    public string? Unprotect(string stored)
    {
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                Convert.FromBase64String(stored), Entropy, DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return null; // Settings copied from another user or PC.
        }
    }
}
