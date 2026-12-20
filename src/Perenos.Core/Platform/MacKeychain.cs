using System.Diagnostics;
using System.Text;

namespace Perenos.Core.Ipatool;

/// <summary>Stores the ipatool passphrase in the current user's macOS login keychain.</summary>
/// <remarks>
/// The item is created with a user-level ACL (<c>security -A</c>), the macOS analogue of
/// Windows DPAPI CurrentUser: processes of the same user read it without per-application
/// prompts. An app-bound ACL would stop trusting the binary after every ad-hoc re-signed
/// update and raise authorization dialogs (OSStatus -60006). The passphrase is passed as
/// a short-lived argument of the Apple-signed <c>security</c> tool and can briefly appear
/// in the process list; the exposure window and threat model are documented in SECURITY.md.
/// </remarks>
internal sealed class MacKeychain(string service)
{
    public static MacKeychain Default { get; } = new("Perenos.ipatool.session");
    private const string Account = "ipatool-keychain-passphrase";
    private const int ItemNotFound = 44;

    public string? Read()
    {
        var (status, output) = Run("find-generic-password", "-s", service, "-a", Account, "-w");
        if (status == ItemNotFound)
            return null;
        if (status != 0)
            throw KeychainError("read the login keychain", status, output);
        return output.Trim();
    }

    public void Write(string passphrase)
    {
        var (status, output) = Run("add-generic-password", "-U", "-A", "-s", service, "-a", Account, "-w", passphrase);
        if (status != 0)
        {
            // An item left by an older build can carry an app-bound ACL; replace it once.
            Run("delete-generic-password", "-s", service, "-a", Account);
            (status, output) = Run("add-generic-password", "-A", "-s", service, "-a", Account, "-w", passphrase);
        }
        if (status != 0)
            throw KeychainError("save to the login keychain", status, output);
    }

    private static IpatoolException KeychainError(string operation, int status, string output) =>
        new(IpatoolErrorKind.KeychainAccess, $"Could not {operation} (security exit {status}): {output.Trim()}");

    private static (int Status, string Output) Run(params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "/usr/bin/security",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);
        using var process = Process.Start(psi)!;
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        // A locked keychain can leave security waiting for a GUI prompt forever; bound the wait.
        if (!process.WaitForExit(30000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            throw new IpatoolException(IpatoolErrorKind.KeychainAccess,
                "The macOS security tool did not respond within 30 s. Unlock the login keychain and try again.");
        }
        var stdout = stdoutTask.GetAwaiter().GetResult();
        var stderr = stderrTask.GetAwaiter().GetResult();
        return (process.ExitCode, stderr.Length > 0 ? stderr : stdout);
    }
}
