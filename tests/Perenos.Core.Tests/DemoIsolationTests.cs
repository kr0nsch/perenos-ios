namespace Perenos.Core.Tests;

[Collection("Environment")]
public sealed class DemoIsolationTests
{
    [Theory]
    [InlineData("PERENOS_DEMO")]
    [InlineData("APPBRIDGE_DEMO")]
    public void DemoNeverUsesRealApplicationData(string flag)
    {
        var previous = Environment.GetEnvironmentVariable(flag);
        var directory = TestPaths.TempDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, AppPaths.PortableMarkerFileName), "");
            Environment.SetEnvironmentVariable(flag, "1");
            var paths = AppPaths.Detect(directory);
            Assert.True(paths.IsPortable);
            Assert.StartsWith(Path.GetTempPath(), paths.DataDirectory);
            Assert.NotEqual(Path.Combine(directory, "Data"), paths.DataDirectory);
            Assert.Equal(paths.DataDirectory, AppPaths.Detect(directory).DataDirectory);
            Assert.Contains($"PerenosDemo-{Environment.ProcessId}", paths.DataDirectory);
            Assert.NotEqual(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppPaths.ProductFolderName), paths.DataDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable(flag, previous);
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PreparingDemoNeverDeletesExistingFiles(bool withExamples)
    {
        var previous = Environment.GetEnvironmentVariable("PERENOS_DEMO");
        var previousSaved = Environment.GetEnvironmentVariable("PERENOS_DEMO_SAVED");
        try
        {
            Environment.SetEnvironmentVariable("PERENOS_DEMO", "1");
            Environment.SetEnvironmentVariable("PERENOS_DEMO_SAVED", withExamples ? "1" : "0");
            var paths = AppPaths.Detect();
            Assert.StartsWith(Path.Combine(Path.GetTempPath(), $"PerenosDemo-{Environment.ProcessId}"), paths.DataDirectory);
            Directory.CreateDirectory(paths.DefaultDownloadDirectory);
            var existing = Path.Combine(paths.DefaultDownloadDirectory, "notes.txt");
            File.WriteAllText(existing, "keep");
            using var services = Perenos.Services.AppServices.Create();
            Assert.True(services.IsDemo);
            Assert.Equal(paths.DefaultDownloadDirectory, services.DownloadDirectory);
            Assert.Equal("keep", File.ReadAllText(existing));
            File.Delete(existing);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PERENOS_DEMO", previous);
            Environment.SetEnvironmentVariable("PERENOS_DEMO_SAVED", previousSaved);
        }
    }
}
