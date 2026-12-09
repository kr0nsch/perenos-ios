using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Perenos.Core.Ipatool;

/// <summary>
/// Stores the ipatool passphrase on Linux using the freedesktop Secret Service (via
/// <c>secret-tool</c>) when an unlocked keyring is available, falling back to a mode-0600
/// key file inside the private ipatool directory on headless or minimal desktops.
/// </summary>
[SupportedOSPlatform("linux")]
internal static class LinuxKeyring
{
    private const string Service = "Perenos.ipatool.session";
    private const string Account = "ipatool-keychain-passphrase";
    private const string KeyFileName = "keychain.key";

    public static string GetOrCreate(string ipatoolHome, bool allowSecretService = true)
    {
        var keyFile = Path.Combine(ipatoolHome, KeyFileName);
        if (File.Exists(keyFile))
        {
            var existingFile = File.ReadAllText(keyFile, Encoding.UTF8).Trim();
            if (existingFile.Length > 0)
            {
                EnsurePrivatePermissions(ipatoolHome, keyFile);
                return existingFile;
            }
        }

        if (allowSecretService && TryReadSecretService() is { Length: > 0 } existingSecret)
            return existingSecret;

        var passphrase = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        if (allowSecretService && TryWriteSecretService(passphrase))
            return passphrase;

        Directory.CreateDirectory(ipatoolHome);
        File.SetUnixFileMode(ipatoolHome, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var tempFile = keyFile + ".tmp";
        File.WriteAllText(tempFile, passphrase, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.SetUnixFileMode(tempFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(tempFile, keyFile, overwrite: true);
        EnsurePrivatePermissions(ipatoolHome, keyFile);
        return passphrase;
    }

    private static void EnsurePrivatePermissions(string directory, string keyFile)
    {
        try
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.SetUnixFileMode(keyFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch (IOException ex)
        {
            AppLog.Debug($"Could not tighten permissions on {keyFile}: {ex.Message}");
        }
    }

    private static string? TryReadSecretService()
    {
        try
        {
            var (status, output) = RunSecretTool(stdin: null, "lookup", "service", Service, "account", Account);
            return status == 0 && output.Trim() is { Length: > 0 } secret ? secret : null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool TryWriteSecretService(string passphrase)
    {
        try
        {
            var (status, _) = RunSecretTool(
                stdin: passphrase,
                "store",
                "--label=Perenos Apple Account session",
                "service", Service,
                "account", Account);
            return status == 0;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            return false;
        }
    }

    private static (int Status, string Output) RunSecretTool(string? stdin, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "secret-tool",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = stdin is not null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start secret-tool.");
        if (stdin is not null)
        {
            process.StandardInput.Write(stdin);
            process.StandardInput.Close();
        }
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(10000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
            return (-1, "");
        }
        var stdout = stdoutTask.GetAwaiter().GetResult();
        _ = stderrTask.GetAwaiter().GetResult();
        return (process.ExitCode, stdout);
    }
}
