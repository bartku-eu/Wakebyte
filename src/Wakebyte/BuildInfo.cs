using System;
using System.Linq;
using System.Reflection;
namespace Wakebyte;
public static class BuildInfo
{
    private static Assembly Assembly => typeof(BuildInfo).Assembly;
    public static string InformationalVersion => Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "RC Build 000000000";
    public static string Display => InformationalVersion.Replace(" Build ", " · Build ");
    public static string Phase => InformationalVersion.Split(" Build ")[0];
    public static string VersionDisplay => InformationalVersion.StartsWith("Version ", StringComparison.Ordinal)
        ? InformationalVersion.Split(" Build ")[0]["Version ".Length..]
        : Phase;
    public static string BuildId => InformationalVersion.Split(" Build ").ElementAtOrDefault(1) ?? "000000000";
    public static string Version => InformationalVersion;
    public static string Build => BuildId;
    public static string Runtime => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
}
