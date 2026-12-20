using Perenos.Core;

namespace Perenos.Core.Tests;

public class AutoUpdateApplierTests
{
    [Fact]
    public void InstallerScriptWaitsForExitAndRelaunchesSilently()
    {
        Assert.Contains("/SILENT /SUPPRESSMSGBOXES /NORESTART", WindowsUpdateApplier.InstallerScript);
        Assert.Contains(@"start """" ""%PERENOS_APP%\Perenos.exe""", WindowsUpdateApplier.InstallerScript);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task IncompleteOrDataBearingPackagesDoNotTouchTheInstallation(bool missingEngine, bool containsData)
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var (app, archive) = CreatePortableFixture(root, missingEngine, containsData);
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                PortableUpdate.PrepareAsync(app, archive, windows: true, CancellationToken.None));
            Assert.Equal("private", File.ReadAllText(Path.Combine(app, "Data", "settings.json")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(app, "Perenos.exe")));
            Assert.Empty(Directory.GetDirectories(root, ".perenos-update-*"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [WindowsFact]
    public async Task WindowsPortableSwapRestoresOriginalOnFailedDataMoveAndPreservesPreviousBackups()
    {
        foreach (var fail in new[] { false, true })
        {
            var root = TestPaths.TempDirectory();
            try
            {
                var (app, archive) = CreatePortableFixture(root);
                var update = await PortableUpdate.PrepareAsync(app + Path.DirectorySeparatorChar, archive, windows: true, CancellationToken.None);
                Assert.Equal(root, Directory.GetParent(update.Work)!.FullName);
                var script = WindowsUpdateApplier.PortableScript
                    .Replace(@"start """" ""%PERENOS_APP%\Perenos.exe""", "echo restart");
                if (fail)
                    script = script.Replace(@"move ""%PERENOS_PREVIOUS%\Data""", @"move ""%PERENOS_PREVIOUS%\missing""");
                var start = WindowsUpdateApplier.CreateHelper(Path.GetDirectoryName(archive)!, script, 99999999);
                update.Configure(start);
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                using var process = System.Diagnostics.Process.Start(start)!;
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));

                Assert.Equal(fail ? "old" : "new", File.ReadAllText(Path.Combine(app, "Perenos.exe")));
                Assert.True(process.ExitCode == (fail ? 1 : 0), $"exit {process.ExitCode}: {await process.StandardOutput.ReadToEndAsync()} {await process.StandardError.ReadToEndAsync()}");
                Assert.Equal("private", File.ReadAllText(Path.Combine(app, "Data", "settings.json")));
                Assert.Equal("unrelated", File.ReadAllText(Path.Combine(app + ".old", "keep.txt")));
                Assert.False(Directory.Exists(update.Previous));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Theory]
    [InlineData("mscordaccore_amd64_amd64_10.0.1526.53008.dll", "original", false)]
    [InlineData("mscordaccore_arm64_arm64_10.0.1626.57010.dll", "original", false)]
    [InlineData("mscordaccore_amd64_amd64_10.0.1526.53008.dll", "personal", true)]
    [InlineData("mscordaccore_amd64_amd64_copy.dll", "original", true)]
    [InlineData("other.dll", "original", true)]
    public async Task RuntimePatchOnlyReplacesExactDiagnosticDuplicates(string name, string contents, bool manual)
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var (app, archive) = CreatePortableFixture(root);
            File.WriteAllText(Path.Combine(app, "mscordaccore.dll"), "original");
            File.WriteAllText(Path.Combine(app, name), contents);
            var update = await PortableUpdate.PrepareAsync(app, archive, windows: true, CancellationToken.None);
            File.WriteAllText(Path.Combine(update.Next, "mscordaccore.dll"), "serviced");
            Assert.Equal(manual, update.NeedsManualInstall);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task PortablePreparationDoesNotDisplaceCustomFilesOrInterruptNewActivity(bool customFile, bool userBecameBusy)
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var (app, archive) = CreatePortableFixture(root);
            var custom = Path.Combine(app, "notes.txt");
            if (customFile)
                File.WriteAllText(custom, "keep");
            var paths = new AppPaths(app, true, Path.Combine(app, "Data"), Path.Combine(app, "Data", "Downloads"));
            string? opened = null;
            var applier = new WindowsUpdateApplier(paths, () => userBecameBusy) { OpenArchive = path => opened = path };
            var outcome = await applier.ApplyAsync(new ReleaseAsset("package.zip", "", 0), archive);
            Assert.Equal(userBecameBusy ? UpdateOutcome.Deferred : UpdateOutcome.FallbackOpened, outcome);
            Assert.Equal(userBecameBusy ? null : archive, opened);
            Assert.Equal("private", File.ReadAllText(Path.Combine(app, "Data", "settings.json")));
            Assert.Equal("old", File.ReadAllText(Path.Combine(app, "Perenos.exe")));
            if (customFile)
                Assert.Equal("keep", File.ReadAllText(custom));
            Assert.Empty(Directory.GetDirectories(root, ".perenos-update-*"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static (string App, string Archive) CreatePortableFixture(string root, bool missingEngine = false, bool containsData = false)
    {
        var app = Directory.CreateDirectory(Path.Combine(root, "Моя папка & 100% ! (portable)")).FullName;
        Directory.CreateDirectory(Path.Combine(app, "Data"));
        Directory.CreateDirectory(app + ".old");
        File.WriteAllText(Path.Combine(app + ".old", "keep.txt"), "unrelated");
        File.WriteAllText(Path.Combine(app, "Perenos.exe"), "old");
        File.WriteAllText(Path.Combine(app, "portable.txt"), "portable");
        File.WriteAllText(Path.Combine(app, "Data", "settings.json"), "private");
        var staging = Directory.CreateDirectory(Path.Combine(root, "staging")).FullName;
        var archive = Path.Combine(staging, "package.zip");
        using var zip = System.IO.Compression.ZipFile.Open(archive, System.IO.Compression.ZipArchiveMode.Create);
        using (var file = new StreamWriter(zip.CreateEntry("Perenos/Perenos.exe").Open()))
            file.Write("new");
        zip.CreateEntry("Perenos/portable.txt");
        if (!missingEngine)
            zip.CreateEntry("Perenos/tools/ipatool.exe");
        if (containsData)
            zip.CreateEntry("Perenos/Data/settings.json");
        return (app, archive);
    }

    [Fact]
    public void MacScriptRollsBackAndWaitsForOldProcess()
    {
        var script = MacUpdateApplier.SwapScript;
        const string bundle = "/Applications/$USER \"quotes\".app";
        var start = MacUpdateApplier.Helper(script, bundle, "/tmp/work", "4321", "/tmp/file.dmg");
        Assert.DoesNotContain(bundle, start.ArgumentList[1]);
        Assert.Contains(bundle, start.ArgumentList);
        Assert.Contains("mv \"$previous\" \"$bundle\"", script);
        Assert.Contains("while kill -0 \"$3\"", script);
        Assert.True(script.IndexOf("while kill", StringComparison.Ordinal) < script.IndexOf("mv \"$bundle\"", StringComparison.Ordinal));
        Assert.Contains("hdiutil attach -nobrowse -readonly", MacUpdateApplier.PrepareScript);
        Assert.Contains("codesign --verify", MacUpdateApplier.PrepareScript);
    }

    [Fact]
    public void LinuxPortableSwapKeepsDataWithTheOriginalUntilTheLastRename()
    {
        var script = LinuxUpdateApplier.PortableScript;
        Assert.Contains("while kill -0 \"$1\"", script);
        Assert.Contains("mv -T -- \"$previous\" \"$app\"", script);
        Assert.True(script.IndexOf("mv -T -- \"$src\" \"$app\"", StringComparison.Ordinal)
            < script.IndexOf("mv -T -- \"$previous/Data\" \"$app/Data\"", StringComparison.Ordinal));
        Assert.DoesNotContain("rm -rf -- \"$app\"", script);
    }
}
