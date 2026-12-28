using System.Diagnostics;
using Perenos.Core;

namespace Perenos.Services;

public static class Shell
{
    public static bool Open(string target)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
                Process.Start(new ProcessStartInfo("open") { ArgumentList = { target } });
            else if (OperatingSystem.IsLinux())
                Process.Start(new ProcessStartInfo("xdg-open") { ArgumentList = { target } });
            else
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Could not open the requested item ({ex.GetType().Name}).");
            return false;
        }
    }
}
