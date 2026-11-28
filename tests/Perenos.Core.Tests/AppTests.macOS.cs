using System.Diagnostics;
using System.Runtime.Versioning;

namespace Perenos.Core.Tests;

[SupportedOSPlatform("macos")]
public sealed class MacAppTests
{
    [MacKeychainFact]
    public void KeychainPassphraseIsStableAndReadableWithoutPrompts()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var first = Ipatool.KeychainPassphrase.GetOrCreate(dir);
            var second = Ipatool.KeychainPassphrase.GetOrCreate(dir);
            Assert.Equal(first, second);
            Assert.True(first.Length >= 40);
            Assert.Equal(first, Ipatool.MacKeychain.Read());
        }
        finally
        {
            DeletePassphraseItem();
            Directory.Delete(dir, true);
        }
    }

    [MacKeychainFact]
    public void PassphraseRewriteKeepsUserLevelAccess()
    {
        try
        {
            Ipatool.MacKeychain.Write("first-passphrase-value");
            Ipatool.MacKeychain.Write("second-passphrase-value");
            Assert.Equal("second-passphrase-value", Ipatool.MacKeychain.Read());
        }
        finally
        {
            DeletePassphraseItem();
        }
    }

    [MacFact]
    public void MissingPassphraseReadsAsNull()
    {
        DeletePassphraseItem();
        Assert.Null(Ipatool.MacKeychain.Read());
    }

    private static void DeletePassphraseItem()
    {
        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/security",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.ArgumentList.Add("delete-generic-password");
        psi.ArgumentList.Add("-s");
        psi.ArgumentList.Add("Perenos.ipatool.session");
        psi.ArgumentList.Add("-a");
        psi.ArgumentList.Add("ipatool-keychain-passphrase");
        using var process = Process.Start(psi)!;
        process.WaitForExit();
    }
}