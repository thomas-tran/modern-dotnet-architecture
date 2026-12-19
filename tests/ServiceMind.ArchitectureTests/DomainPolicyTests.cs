using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace ServiceMind.ArchitectureTests;

/// <summary>
/// Chapter 6: the rule that decides belongs in a policy with no infrastructure, so it can be read and tested alone.
/// ArchUnitNET reads the compiled IL, so these rules see calls inside method bodies, not only signatures.
/// </summary>
public sealed class DomainPolicyTests
{
    private static readonly string[] Infrastructure =
    [
        "Microsoft.AspNetCore", "Microsoft.Data", "Microsoft.EntityFrameworkCore", "Microsoft.Extensions.Configuration",
        "Microsoft.Extensions.Hosting", "Npgsql", "System.Data", "System.IO", "System.Net.Http", "Azure",
        "Sinew.Messaging", "Sinew.Store", "Sinew.Transport"
    ];

    private static readonly string[] Database = ["Microsoft.Data", "Npgsql", "System.Data"];

    // Types that make approval decisions while also talking to the database, found when phase 1 took the baseline.
    // Phase 2 moves the Requests decision into a pure policy; the onboarding demo keeps its store-based approval.
    private static readonly string[] ApprovalInsideStoreBaseline =
    [
        "ServiceMind.Demo.DemoStore"
    ];

    [Fact]
    public void Policy_and_domain_types_do_not_depend_on_infrastructure()
    {
        IArchRule rule = Types().That().HaveNameEndingWith("Policy")
            .Or().ResideInNamespaceMatching(@"\.Domain(\.|$)")
            .Should().NotDependOnAny(Types(true).That().ResideInNamespaceMatching(InfrastructurePattern()))
            .Because("Chapter 6 keeps the deciding rule free of storage, transport and web concerns");
        rule.Check(ServiceMindAssemblies.Architecture);
    }

    [Fact]
    public void The_eligibility_policy_is_pure()
    {
        var policy = Type("ServiceMind.Eligibility.RequestPolicy");
        Assert.Empty(DependenciesIn(policy, Infrastructure));
    }

    [Fact]
    public void Onboarding_approval_decisions_inside_database_code_match_the_baseline()
    {
        var actual = ServiceMindAssemblies.Architecture.Types
            .Where(type => type.Assembly.FullName.StartsWith("ServiceMind.Demo,", StringComparison.Ordinal))
            .Where(type => !IsCompilerGenerated(type))
            .Where(type => type.GetMethodMembers().Any(method => method.Name.StartsWith("Approve", StringComparison.Ordinal)))
            .Where(type => DependenciesIn(type, Database).Any())
            .Select(type => type.FullName)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(ApprovalInsideStoreBaseline.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    private static IType Type(string fullName) =>
        ServiceMindAssemblies.Architecture.Types.Single(type => type.FullName == fullName);

    // Dependencies of a type and of the compiler-generated types that hold its lambdas and async state machines.
    private static IEnumerable<string> DependenciesIn(IType owner, string[] namespaces) =>
        ServiceMindAssemblies.Architecture.Types
            .Where(type => type.FullName == owner.FullName || type.FullName.StartsWith(owner.FullName + "+", StringComparison.Ordinal)
                || type.FullName.StartsWith(owner.FullName + "/", StringComparison.Ordinal))
            .SelectMany(type => type.Dependencies)
            .Select(dependency => dependency.Target)
            .Where(target => namespaces.Any(prefix => target.Namespace.FullName == prefix
                || target.Namespace.FullName.StartsWith(prefix + ".", StringComparison.Ordinal)))
            .Select(target => target.FullName)
            .Distinct();

    private static bool IsCompilerGenerated(IType type) => type.Name.Contains('<', StringComparison.Ordinal);

    private static string InfrastructurePattern() =>
        "^(" + string.Join('|', Infrastructure.Select(prefix => prefix.Replace(".", @"\."))) + @")(\.|$)";
}
