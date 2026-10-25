using Avalonia;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Wakebyte.Services;
namespace Wakebyte;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // One writer per user's data directory. Previews never open or modify that directory.
        var preview = Array.Exists(args, x => x.StartsWith("--preview", StringComparison.Ordinal));
        using var mutex = new Mutex(false, "Wakebyte." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(DataStore.DefaultDirectory)))[..24]);
        var ownsMutex = false;
        try
        {
            if (!preview) { try { ownsMutex = mutex.WaitOne(0); } catch (AbandonedMutexException) { ownsMutex = true; } if (!ownsMutex) return; }
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally { if (ownsMutex) mutex.ReleaseMutex(); }
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
