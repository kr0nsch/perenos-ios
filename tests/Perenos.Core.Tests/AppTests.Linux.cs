using System.Runtime.Versioning;
using Perenos.Core;

namespace Perenos.Core.Tests;

[SupportedOSPlatform("linux")]
public sealed class LinuxAppTests
{
    [LinuxFact]
    public void LinuxKeyringFallbackCreatesPrivateKeyFileAndIsStable()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var first = Ipatool.LinuxKeyring.GetOrCreate(dir, allowSecretService: false);
            var second = Ipatool.LinuxKeyring.GetOrCreate(dir, allowSecretService: false);

            Assert.Equal(first, second);
            Assert.True(first.Length >= 40);

            var keyFile = Path.Combine(dir, "keychain.key");
            Assert.True(File.Exists(keyFile));
            var mode = File.GetUnixFileMode(keyFile);
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [LinuxFact]
    public void KeychainPassphraseWorksOnLinux()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            // Seed a private file so the adapter never reads or writes the user's Secret Service item.
            var first = Ipatool.LinuxKeyring.GetOrCreate(dir, allowSecretService: false);
            var second = Ipatool.KeychainPassphrase.GetOrCreate(dir);
            Assert.Equal(first, second);
            Assert.True(first.Length >= 40);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [LinuxFact]
    public async Task RealLinuxIpatoolReportsSignedOutForFreshHome()
    {
        var exe = TestPaths.Ipatool();
        if (exe is null)
            return;

        var home = TestPaths.TempDirectory();
        try
        {
            var client = new Ipatool.IpatoolClient(exe, home, () => Ipatool.LinuxKeyring.GetOrCreate(home, allowSecretService: false));
            var account = await client.GetAccountAsync();

            Assert.Null(account);
            Assert.True(Directory.Exists(Path.Combine(home, ".ipatool")), "ipatool should keep its state inside the private home");
        }
        finally
        {
            Directory.Delete(home, recursive: true);
        }
    }

    [Fact]
    public void ReadsXdgDownloadDirectoryFromUserDirs()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var home = Path.Combine(dir, "home");
            var config = Path.Combine(home, ".config");
            Directory.CreateDirectory(config);
            File.WriteAllText(Path.Combine(config, "user-dirs.dirs"), """
                # XDG dirs
                XDG_DESKTOP_DIR="$HOME/Рабочий стол"
                XDG_DOWNLOAD_DIR="$HOME/Загрузки"
                """);

            var resolved = AppPaths.TryReadXdgDownloadDirectory(config, home);
            Assert.Equal(Path.Combine(home, "Загрузки"), resolved);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
