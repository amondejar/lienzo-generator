using System.Reflection;

namespace Lienzo.Nucleo;

public static class VersionLienzo
{
    /// <summary>La de Directory.Build.props, sin el identificador del commit.</summary>
    public static string Actual { get; } =
        (typeof(VersionLienzo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];
}
