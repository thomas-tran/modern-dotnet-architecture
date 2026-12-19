using System.Reflection;
using ArchUnitNET.Loader;
using ArchitectureModel = ArchUnitNET.Domain.Architecture;

namespace ServiceMind.ArchitectureTests;

/// <summary>The companion's application assemblies, loaded once for reflection and once for ArchUnitNET.</summary>
internal static class ServiceMindAssemblies
{
    public static Assembly Demo { get; } = typeof(Demo.DemoStore).Assembly;
    public static Assembly Eligibility { get; } = typeof(Eligibility.RequestPolicy).Assembly;

    /// <summary>Every ServiceMind application assembly next to the tests, found by name so that moved modules stay covered.</summary>
    public static IReadOnlyList<Assembly> Application { get; } = LoadApplication();

    public static ArchitectureModel Architecture { get; } =
        new ArchLoader().LoadAssemblies([.. Application]).Build();

    public static string RepositoryRoot { get; } = typeof(ServiceMindAssemblies).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(item => item.Key == "RepositoryRoot").Value!;

    public static bool IsApplication(AssemblyName name) =>
        name.Name is { } value && value.StartsWith("ServiceMind.", StringComparison.Ordinal)
        && !value.EndsWith("Tests", StringComparison.Ordinal);

    private static IReadOnlyList<Assembly> LoadApplication()
    {
        var loaded = new Dictionary<string, Assembly>(StringComparer.Ordinal)
        {
            [Demo.GetName().Name!] = Demo,
            [Eligibility.GetName().Name!] = Eligibility
        };
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "ServiceMind.*.dll"))
        {
            var name = AssemblyName.GetAssemblyName(file);
            if (IsApplication(name) && !loaded.ContainsKey(name.Name!))
                loaded[name.Name!] = Assembly.Load(name);
        }
        return [.. loaded.Values.OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)];
    }
}
