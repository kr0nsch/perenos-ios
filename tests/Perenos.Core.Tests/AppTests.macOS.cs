using System.Diagnostics;
using System.Runtime.Versioning;

namespace Perenos.Core.Tests;

[SupportedOSPlatform("macos")]
public sealed class MacAppTests
{
    // Each test instance owns its item. Never delete or rewrite a user's actual session.
    private readonly string _service = $"Perenos.Tests.{Guid.NewGuid():N}";

    [MacKeychainFact]
    public void KeychainPassphraseIsStableAndReadableWithoutPrompts()
    {
        var keychain = new Ipatool.MacKeychain(_service);
        try
        {
            var first = Ipatool.KeychainPassphrase.GetOrCreateMac(keychain);
            var second = Ipatool.KeychainPassphrase.GetOrCreateMac(keychain);
            Assert.Equal(first, second);
            Assert.True(first.Length >= 40);
            Assert.Equal(first, keychain.Read());
        }
        finally
        {
            DeletePassphraseItem();
        }
    }

    [MacKeychainFact]
    public void PassphraseRewriteKeepsUserLevelAccess()
    {
        try
        {
            var keychain = new Ipatool.MacKeychain(_service);
            keychain.Write("first-passphrase-value");
            keychain.Write("second-passphrase-value");
            Assert.Equal("second-passphrase-value", keychain.Read());
        }
        finally
        {
            DeletePassphraseItem();
        }
    }

    [MacFact]
    public void MissingPassphraseReadsAsNull()
    {
        Assert.Null(new Ipatool.MacKeychain(_service).Read());
    }

    private void DeletePassphraseItem()
    {
        Assert.StartsWith("Perenos.Tests.", _service);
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
        psi.ArgumentList.Add(_service);
        psi.ArgumentList.Add("-a");
        psi.ArgumentList.Add("ipatool-keychain-passphrase");
        using var process = Process.Start(psi)!;
        if (!process.WaitForExit(30000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Timed out cleaning up the test keychain item.");
        }
        Assert.True(process.ExitCode is 0 or 44);
    }
}
