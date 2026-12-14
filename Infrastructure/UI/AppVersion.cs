using System.Reflection;

namespace WordOptimization.Infrastructure.UI;

public static class AppVersion
{
    /// <summary>"1.0.0" (the "+commit" build suffix is removed).</summary>
    public static string Current { get; } = Read();

    private static string Read()
    {
        Assembly assembly = typeof(AppVersion).Assembly;
        string? version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                          ?? assembly.GetName().Version?.ToString(3);
        if (string.IsNullOrWhiteSpace(version))
            return "?";
        int plus = version.IndexOf('+');
        return plus >= 0 ? version[..plus] : version;
    }
}
