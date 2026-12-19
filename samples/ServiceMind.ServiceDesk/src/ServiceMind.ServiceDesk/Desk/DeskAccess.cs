using Sinew;

namespace ServiceMind.ServiceDesk.Desk;

internal static class DeskAccess
{
    internal const string ServiceDesk = "service-desk";
    internal const string NetworkSupport = "network-support";
    internal const string PayrollSupport = "payroll-support";
    internal const string NetworkOnCall = "network-on-call";
    internal const string PayrollOnCall = "payroll-on-call";

    private static readonly (string Queue, string Role)[] Support =
    [
        (ServiceDesk, "ServiceMind.Queue.ServiceDesk"),
        (NetworkSupport, "ServiceMind.Queue.NetworkSupport"),
        (PayrollSupport, "ServiceMind.Queue.PayrollSupport")
    ];

    private static readonly (string Queue, string Role)[] OnCall =
    [
        (NetworkOnCall, "ServiceMind.Queue.NetworkOnCall"),
        (PayrollOnCall, "ServiceMind.Queue.PayrollOnCall")
    ];

    internal static bool IsQueueRole(string role) =>
        Support.Any(entry => entry.Role == role) || OnCall.Any(entry => entry.Role == role);

    internal static string[] SupportQueues(DemoActor actor) => Allowed(actor, Support);
    internal static string[] OnCallQueues(DemoActor actor) => Allowed(actor, OnCall);
    internal static bool AnySupport(DemoActor actor) => Support.Any(entry => Has(actor, entry));
    internal static bool CanHandle(DemoActor actor, string queue) =>
        Support.Any(entry => entry.Queue == queue && Has(actor, entry));
    internal static bool CanAcknowledge(DemoActor actor, string queue) =>
        OnCall.Any(entry => entry.Queue == queue && Has(actor, entry));
    internal static string SpecialistQueue(string service) => service == "vpn" ? NetworkSupport : PayrollSupport;
    internal static string OnCallQueue(string service) => service == "vpn" ? NetworkOnCall : PayrollOnCall;

    internal static string[] RestrictedServices(DemoActor actor)
    {
        var intake = CanHandle(actor, ServiceDesk);
        return new[] { "vpn", "payroll" }.Where(service => actor.IsKnowledgePublisher || intake ||
            CanHandle(actor, SpecialistQueue(service))).ToArray();
    }

    private static string[] Allowed(DemoActor actor, (string Queue, string Role)[] entries) =>
        entries.Where(entry => Has(actor, entry)).Select(entry => entry.Queue).ToArray();
    private static bool Has(DemoActor actor, (string Queue, string Role) entry) =>
        actor.Kind == CallerKind.User && (actor.Roles?.Contains(entry.Role) ?? actor.IsOperator);
}
