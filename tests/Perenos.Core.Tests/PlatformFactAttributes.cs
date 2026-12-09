namespace Perenos.Core.Tests;

internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
            Skip = "This test exercises the Windows platform adapter.";
    }
}

internal sealed class MacFactAttribute : FactAttribute
{
    public MacFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
            Skip = "This test exercises the macOS platform adapter.";
    }
}

internal sealed class MacKeychainFactAttribute : FactAttribute
{
    public MacKeychainFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
            Skip = "This test exercises the macOS platform adapter.";
        else if (Environment.GetEnvironmentVariable("CI") == "true")
            Skip = "Keychain writes block security(1) on headless CI runners; run this test locally on a Mac.";
    }
}

internal sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute()
    {
        if (!OperatingSystem.IsLinux())
            Skip = "This test exercises the Linux platform adapter.";
    }
}
