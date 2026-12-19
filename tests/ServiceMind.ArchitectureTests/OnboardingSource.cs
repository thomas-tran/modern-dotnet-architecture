namespace ServiceMind.ArchitectureTests;

/// <summary>The onboarding demo's C# source files, outside build output.</summary>
internal static class OnboardingSource
{
    public static string Root { get; } = Path.Combine(ServiceMindAssemblies.RepositoryRoot, "src", "ServiceMind.Demo");

    public static IEnumerable<string> Files() =>
        Directory.EnumerateFiles(Root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Relative(path).StartsWith("bin/", StringComparison.Ordinal)
                && !Relative(path).StartsWith("obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

    public static string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');
}
