using Perenos.Core;

namespace Perenos.Core.Tests;

public class AutoUpdateApplierTests
{
    [Fact]
    public void PortableSwapUsesZipRootAndKeepsRollback()
    {
        var script = WindowsUpdateApplier.BuildPortableScript(@"C:\App", @"C:\Stage\app\Perenos", @"C:\Stage", 4321);

        Assert.Contains(@"if not exist ""C:\Stage\app\Perenos\Perenos.exe"" exit /b 1", script);
        Assert.Contains(@"move /y ""C:\App"" ""C:\App.old""", script);
        Assert.Contains(@"move /y ""C:\Stage\app\Perenos"" ""C:\App""", script);
        Assert.Contains(@"move /y ""C:\App.old"" ""C:\App""", script);
        Assert.Contains(@"move /y ""C:\App\Data"" ""C:\Stage\app\Perenos\Data""", script);
        Assert.Contains("tasklist /FI \"PID eq 4321\"", script);
        Assert.DoesNotContain("rd /s /q \"C:\\App\"", script);
    }

    [Fact]
    public void InstallerScriptWaitsForExitAndRelaunchesSilently()
    {
        var script = WindowsUpdateApplier.BuildInstallerScript(@"C:\Stage\setup.exe", @"C:\App", @"C:\Stage", 4321);

        Assert.Contains("tasklist /FI \"PID eq 4321\"", script);
        Assert.Contains("/SILENT /SUPPRESSMSGBOXES /NORESTART", script);
        Assert.Contains(@"start """" ""C:\App\Perenos.exe""", script);
    }

    [Fact]
    public void MacScriptRollsBackAndWaitsForOldProcess()
    {
        var script = MacUpdateApplier.BuildScript("/tmp/update.dmg", "/Applications/Perenos.app", 4321);

        Assert.Contains("mv \"/Applications/Perenos.app\" \"/Applications/Perenos.app.old\"", script);
        Assert.Contains("mv \"/Applications/Perenos.app.old\" \"/Applications/Perenos.app\"", script);
        Assert.Contains("while kill -0 4321 2>/dev/null; do sleep 0.3; done", script);
        Assert.Contains("hdiutil attach -nobrowse -readonly", script);
    }

    [Fact]
    public void LinuxPortableSwapUsesTarRootAndKeepsRollback()
    {
        var script = LinuxUpdateApplier.BuildPortableScript("/home/user/Perenos", "/tmp/stage/update.tar.gz", "/tmp/stage", 4321);

        Assert.Contains("while kill -0 4321 2>/dev/null; do sleep 0.3; done", script);
        Assert.Contains("tar -xzf \"/tmp/stage/update.tar.gz\" -C \"$extracted\"", script);
        Assert.Contains("mv \"/home/user/Perenos\" \"/home/user/Perenos.old\"", script);
        Assert.Contains("mv \"/home/user/Perenos.old\" \"/home/user/Perenos\"", script);
        Assert.Contains("if [ -d \"/home/user/Perenos/Data\" ]; then mv \"/home/user/Perenos/Data\" \"$src/Data\"; fi", script);
    }
}