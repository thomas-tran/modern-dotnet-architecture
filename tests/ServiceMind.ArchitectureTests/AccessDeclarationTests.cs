using System.Reflection;
using Sinew;

namespace ServiceMind.ArchitectureTests;

/// <summary>Every command and query states who may send it, so no handler is reachable by accident.</summary>
public sealed class AccessDeclarationTests
{
    [Fact]
    public void Every_command_and_query_declares_access()
    {
        var undeclared =
            from assembly in ServiceMindAssemblies.Application
            from type in assembly.GetTypes()
            where type is { IsAbstract: false, IsInterface: false } && IsRequest(type)
                && type.GetCustomAttribute<AccessAttribute>() is null
            select type.FullName;
        Assert.Empty(undeclared);
    }

    [Fact]
    public void The_onboarding_demo_has_commands_and_queries_to_check()
    {
        Assert.Contains(ServiceMindAssemblies.Demo.GetTypes(), IsRequest);
    }

    private static bool IsRequest(Type type) => type.GetInterfaces().Any(contract =>
        contract.Namespace == "Sinew" && contract.Name.Split('`')[0] is "ICommand" or "IQuery" or "IStreamQuery");
}
