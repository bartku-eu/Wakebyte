using System;
using System.Reflection;
using System.Linq;
namespace Wakebyte;
public static class BuildInfo
{
    private static Assembly Assembly => typeof(BuildInfo).Assembly;
    public static string Version => Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0";
    public static string Build => Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(x => x.Key == "BuildStamp")?.Value ?? "development";
    public static string Display => $"Wakebyte {Version}";
    public static string Runtime => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
}
