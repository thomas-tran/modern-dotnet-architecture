using System.Reflection;

namespace ServiceMind.ArchitectureTests;

/// <summary>
/// Chapter 7: modules reference each other only through public contracts, and hosts compose them. Inside the onboarding
/// host, <see cref="OnboardingTableOwnershipTests"/> checks that the host's own SQL stays out of the modules' tables.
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
        Assert.Contains("ServiceMind.Fulfilment", names);
        Assert.Contains("ServiceMind.Fulfilment.Contracts", names);
    }

    [Fact]
    public void Each_module_sees_the_other_only_through_its_contracts()
    {
        // Fulfilment reads Requests' instructions and start facts; Requests consumes Fulfilment's resource outcomes.
        // Neither module references the other's implementation assembly.
        Assert.Equal(["ServiceMind.Fulfilment.Contracts", "ServiceMind.Requests.Contracts"], ApplicationReferences("ServiceMind.Fulfilment"));
        Assert.Equal(["ServiceMind.Fulfilment.Contracts", "ServiceMind.Requests.Contracts"], ApplicationReferences("ServiceMind.Requests"));
        Assert.DoesNotContain("ServiceMind.Fulfilment", ApplicationReferences("ServiceMind.Requests"));
        Assert.DoesNotContain("ServiceMind.Requests", ApplicationReferences("ServiceMind.Fulfilment"));
    }

    [Fact]
    public void Contracts_assemblies_reference_no_other_application_assembly()
    {
        var violations =
            from assembly in ServiceMindAssemblies.Application
            where assembly.GetName().Name!.EndsWith(".Contracts", StringComparison.Ordinal)
            from reference in assembly.GetReferencedAssemblies()
            where ServiceMindAssemblies.IsApplication(reference)
            select $"{assembly.GetName().Name} -> {reference.Name}";
        Assert.Empty(violations);
    }

    [Fact]
    public void Among_the_modules_only_Fulfilment_uses_cloud_credentials()
    {
        // Provider credentials belong to the Fulfilment worker. The host uses its own managed identity for the broker.
        // The credential types compile to Azure.Core and Azure.Identity, so any Azure SDK reference counts.
        var users =
            from assembly in ServiceMindAssemblies.Application
            where assembly.EntryPoint is null
            where assembly.GetReferencedAssemblies().Any(reference =>
                reference.Name!.StartsWith("Azure.", StringComparison.Ordinal))
            select assembly.GetName().Name;
        Assert.Equal(["ServiceMind.Fulfilment"], users);
    }

    [Fact]
    public void Modules_expose_their_internals_only_to_their_own_tests()
    {
        // Hosts compose a module through its public registration, operations and readers, never its internals.
        string[] modules = ["ServiceMind.Requests", "ServiceMind.Fulfilment"];
        var leaks =
            from assembly in modules.Select(name => ServiceMindAssemblies.Application.Single(item => item.GetName().Name == name))
            from attribute in assembly.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>()
            where !attribute.AssemblyName.EndsWith("Tests", StringComparison.Ordinal)
                && !attribute.AssemblyName.StartsWith("DynamicProxyGenAssembly2", StringComparison.Ordinal)
            select $"{assembly.GetName().Name} exposes internals to {attribute.AssemblyName}";
        Assert.Empty(leaks);
    }

    private static string[] ApplicationReferences(string name) =>
        [.. ServiceMindAssemblies.Application.Single(assembly => assembly.GetName().Name == name)
            .GetReferencedAssemblies()
            .Where(ServiceMindAssemblies.IsApplication)
            .Select(reference => reference.Name!)
            .Order(StringComparer.Ordinal)];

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
