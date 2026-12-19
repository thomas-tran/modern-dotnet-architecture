using System.Reflection;

namespace ServiceMind.ArchitectureTests;

/// <summary>
/// Chapter 7: modules reference each other only through public contracts. Between assemblies this already holds and is
/// enforced. Inside the onboarding demo it does not hold yet, so <see cref="OnboardingTableOwnershipTests"/> records the
/// current exceptions as a baseline that later phases remove.
/// </summary>
public sealed class ModuleBoundaryTests
{
    [Fact]
    public void The_tests_load_the_onboarding_eligibility_and_module_assemblies()
    {
        var names = ServiceMindAssemblies.Application.Select(assembly => assembly.GetName().Name).ToArray();
        Assert.Contains("ServiceMind.Demo", names);
        Assert.Contains("ServiceMind.Eligibility", names);
        Assert.Contains(names, name => name!.StartsWith("ServiceMind.Requests", StringComparison.Ordinal));
    }

    [Fact]
    public void Modules_reference_other_application_assemblies_only_through_contracts()
    {
        // Hosts (assemblies with an entry point) compose modules. A module may only see another module's contracts and
        // the shared building blocks.
        var violations =
            from assembly in ServiceMindAssemblies.Application
            where assembly.EntryPoint is null
            from reference in assembly.GetReferencedAssemblies()
            where ServiceMindAssemblies.IsApplication(reference) && !IsSharedSurface(reference.Name!)
            select $"{assembly.GetName().Name} -> {reference.Name}";
        Assert.Empty(violations);
    }

    [Fact]
    public void Hosts_do_not_reference_other_hosts()
    {
        var hosts = ServiceMindAssemblies.Application.Where(assembly => assembly.EntryPoint is not null)
            .Select(assembly => assembly.GetName().Name!).ToHashSet(StringComparer.Ordinal);
        var violations =
            from assembly in ServiceMindAssemblies.Application
            from reference in assembly.GetReferencedAssemblies()
            where hosts.Contains(reference.Name!)
            select $"{assembly.GetName().Name} -> {reference.Name}";
        Assert.Empty(violations);
    }

    [Fact]
    public void The_onboarding_host_contains_no_service_desk_code()
    {
        string[] desk = ["Analytics", "Automation", "Desk", "Equipment", "Integrations", "Inventory", "Knowledge",
            "MajorIncidents", "Operations", "Paging", "ServiceDesk"];
        var namespaces = ServiceMindAssemblies.Demo.GetTypes()
            .Select(type => type.Namespace)
            .Where(name => name is not null && desk.Any(part => name.Split('.').Contains(part)))
            .Distinct();
        Assert.Empty(namespaces);

        var deskTables = new[] { "automation_", "desk_", "discovery_", "equipment_", "incident_sla", "inventory_", "major_",
            "monitoring_", "ops_", "paging_", "pilot_", "recovery_", "remediation_", "simulated_", "sla_" };
        var mentions =
            from file in OnboardingSource.Files()
            let text = File.ReadAllText(file)
            from table in deskTables
            where text.Contains(table, StringComparison.Ordinal)
            select $"{OnboardingSource.Relative(file)} mentions {table}";
        Assert.Empty(mentions);
    }

    private static bool IsSharedSurface(string name) =>
        name.EndsWith(".Contracts", StringComparison.Ordinal) || name.EndsWith(".SharedKernel", StringComparison.Ordinal)
        || name.EndsWith(".ServiceDefaults", StringComparison.Ordinal);
}
