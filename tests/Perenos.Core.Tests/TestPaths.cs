using System.Runtime.InteropServices;

namespace Perenos.Core.Tests;

internal static class TestPaths
{
    public static string RepositoryRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Perenos.sln")))
                dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    public static string? Ipatool()
    {
        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        var (rid, file) = OperatingSystem.IsWindows() ? ($"win-{arch}", "ipatool.exe")
            : OperatingSystem.IsMacOS() ? ($"osx-{arch}", "ipatool")
            : ($"linux-{arch}", "ipatool");
        var path = Path.Combine(RepositoryRoot, "artifacts", "tools", rid, file);
        return File.Exists(path) ? path : null;
    }

    public static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "fr-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
