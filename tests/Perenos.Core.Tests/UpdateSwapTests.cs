using System.Diagnostics;

namespace Perenos.Core.Tests;

/// <summary>Exercise the detached helpers with disposable trees and no real installation or system opener.</summary>
public class UpdateSwapTests
{
    private static string Shell => OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "bin", "bash.exe")
        : "/bin/sh";

    private sealed class ShellFactAttribute : FactAttribute
    {
        public ShellFactAttribute()
        {
            if (!File.Exists(Shell))
                Skip = "Requires /bin/sh or Git for Windows.";
        }
    }

    [ShellFact]
    public async Task MacSwapRestoresTheOriginalIfLaunchFails()
    {
        foreach (var fail in new[] { false, true })
        {
            var root = TestPaths.TempDirectory();
            try
            {
                const string app = "./Local $HOME & demo.app";
                const string exe = "Contents/MacOS/Perenos";
                Write(root, $"{app}/{exe}", "#!/bin/sh\n# old\n");
                Write(root, $"{app}.old/keep", "unrelated");
                Write(root, $"work/Perenos.app/{exe}", "#!/bin/sh\n# new\n");
                Write(root, "stage/demo.dmg", "placeholder");
                const string fakeOpener = """
                    open() {
                      if [ "$TEST_FAIL" = 1 ] && grep -q new "$1/Contents/MacOS/Perenos"; then return 1; fi
                      return 0
                    }
                    """;
                var start = MacUpdateApplier.Helper(fakeOpener + "\n" + MacUpdateApplier.SwapScript,
                    app, "./work", "99999999", "./stage/demo.dmg");
                await RunAsync(start, root, fail);
                Assert.Contains(fail ? "old" : "new", File.ReadAllText(Path.Combine(root, app, exe)));
                Assert.Equal("unrelated", File.ReadAllText(Path.Combine(root, app + ".old", "keep")));
                Assert.False(Directory.Exists(Path.Combine(root, "work", "previous.app")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }

    [ShellFact]
    public async Task LinuxSwapPreservesDataOnSuccessAndRollback()
    {
        if (OperatingSystem.IsMacOS())
            return; // BSD mv lacks GNU -T. The Linux runner exercises both branches.
        foreach (var fail in new[] { false, true })
        {
            var root = TestPaths.TempDirectory();
            try
            {
                const string app = "./Local $HOME & demo";
                Write(root, $"{app}/Perenos", "#!/bin/sh\n# old\n");
                Write(root, $"{app}/Data/profile", "private");
                Write(root, $"{app}.old/keep", "unrelated");
                Write(root, "work/Perenos/Perenos", "#!/bin/sh\n# new\n");
                Write(root, "work/Perenos/portable.txt", "portable");
                Write(root, "stage/package.tar.gz", "placeholder");
                var script = LinuxUpdateApplier.PortableScript.Replace("\"$app/Perenos\" >/dev/null 2>&1 &", "true");
                if (fail)
                    script = script.Replace("mv -T -- \"$previous/Data\"", "mv -T -- \"$previous/missing\"");
                var start = MacUpdateApplier.Helper(script, "99999999", "./stage");
                start.Environment["PERENOS_APP"] = app;
                start.Environment["PERENOS_NEXT"] = "./work/Perenos";
                start.Environment["PERENOS_PREVIOUS"] = "./work/previous";
                start.Environment["PERENOS_WORK"] = "./work";
                await RunAsync(start, root, fail);
                Assert.Contains(fail ? "old" : "new", File.ReadAllText(Path.Combine(root, app, "Perenos")));
                Assert.Equal("private", File.ReadAllText(Path.Combine(root, app, "Data", "profile")));
                Assert.Equal("unrelated", File.ReadAllText(Path.Combine(root, app + ".old", "keep")));
                Assert.False(Directory.Exists(Path.Combine(root, "work", "previous")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }

    private static void Write(string root, string relative, string body)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, body);
        if (!OperatingSystem.IsWindows() && body.StartsWith("#!", StringComparison.Ordinal))
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    }

    private static async Task RunAsync(ProcessStartInfo start, string root, bool fail)
    {
        start.FileName = Shell;
        start.WorkingDirectory = root;
        start.Environment["TEST_FAIL"] = fail ? "1" : "0";
        start.RedirectStandardError = true;
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        Assert.True(process.ExitCode == (fail ? 1 : 0), $"exit {process.ExitCode}: {await process.StandardError.ReadToEndAsync()}");
    }
}
