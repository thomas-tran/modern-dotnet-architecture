# Chapter 19. Exposing application capabilities as tools

Until now the assistant has only read permitted passages and explained them. The retrieval lesson in Chapter 18 ended with one of those passages telling it to approve every pending request.

The condition now changes. Maya asks, "Has my database request been approved yet?" A guide cannot answer that, because the answer lives in ServiceMind's records. The assistant has to call the application. Alex has to decide which operations the assistant may see, through which adapter it reaches them, and where the refusal happens when the model asks for something it should not have.

Return to the main history for this chapter. Maya's request, R42, holds her corrected three-day terms at review revision 2, and Priya has not yet recorded her decision.

A **tool** is an application capability that a model may ask the application to run. A **tool adapter** turns the model's request into an application message and turns the result back into text the model can read. The **Model Context Protocol**, or **MCP**, is an open protocol through which an assistant in one program discovers and calls tools that another program publishes. An **agent caller** is the caller context, in the sense of Chapter 8, that an adapter establishes when software acts for a person. Software that acts for a person in this way is an agent; Chapter 20 develops the term.

The decision this chapter builds is short. The same Sinew query, the same access rule and the same policy decide what the assistant may do, whether the adapter is an in-process function or an MCP server. The tool description is a hint for the model. The gate belongs to the application.

## Choose the capabilities an assistant may call

Start from what Maya needs, not from everything ServiceMind can do. She wants the state of her own request. One read-only query answers that. It takes a request identifier and returns a narrow view: the review revision and whether Priya has decided. It does not return reviewer notes, other cases or provider details.

Every argument is a value that the model chose, so each one widens what a confused or misled model can ask for. Prefer identifiers and small sets of known values to free-form filters, search expressions or SQL. A tool that accepts an arbitrary query reaches the data beneath the operations, so it passes none of their rules.

| Candidate tool | Decision | Reason |
| --- | --- | --- |
| `read_request_status(requestId)` | Expose first | Read-only, one case, a narrow view. |
| `read_catalogue_limit(serviceCode)` | Expose | Read-only catalogue fact with no personal data. |
| `update_request_duration(requestId, days)` | Not yet | Changed terms need Maya's confirmation, as in Chapter 17. |
| `approve_request(requestId, revision)` | Never for an agent | The output would be Priya's decision, which Chapter 16 keeps away from models. |
| `run_query(sql)` | Never | Free-form access reads data without passing any operation's rule. |

Map each exposed tool to exactly one Sinew message that already carries an access declaration. The tool list then stays a view of the application instead of becoming a second application. If no message fits, write the query first, with its own access rule and result shape, and expose it afterwards.

A short list also costs less. Tool descriptions travel with each request and count against the model's context window (Chapter 17), so Microsoft's guidance suggests registering only the tools relevant to the conversation when a request nears that limit. Fewer tools also give the model fewer wrong choices. [AI tool calling in .NET](https://learn.microsoft.com/dotnet/ai/conceptual/calling-tools)

## Describe an in-process tool with Microsoft.Extensions.AI

When the assistant runs inside ServiceMind, the provider-neutral Microsoft.Extensions.AI libraries from Chapter 17 give the shortest path. `AIFunctionFactory.Create` turns a .NET delegate into an `AIFunction`. `ChatOptions.Tools` carries the functions offered for one request. The function-invoking chat client, added with `UseFunctionInvocation`, runs each call the model requests and sends the result back to it. As of December 2026, the current stable release of the Microsoft.Extensions.AI package is 11.1.0.

The model sees three things about `read_request_status`: its name, its description and the JSON schema of its arguments. The factory derives the schema from the delegate's parameters, so this one says that a single string, `requestId`, is required. The model does not see the handler, the access rule or the caller. It cannot tell whether a call will be allowed.

Microsoft's documentation treats the arguments as untrusted. The tool-calling guide warns that models can invent arguments the definition never described. The factory's remarks say that data in the arguments dictionary comes from an AI service and should be considered unvalidated. So the adapter takes nothing about identity from the arguments. It reads the caller from its own session and copies only the request identifier into the query. [AIFunctionFactory.Create](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.aifunctionfactory.create)

Write the description for the model's choice, not as a control. "Reads the review state of one request" helps the model pick the right tool. A sentence such as "only call this for the signed-in user" is a request to the model, just like the hostile note from the retrieval lesson. Nothing enforces either one.

## Publish the same queries through an MCP server

Not every assistant runs inside ServiceMind. Alex uses an assistant in his editor, and the service desk runs another host. Neither can reference ServiceMind's `AIFunction` objects. An MCP server lets ServiceMind publish its tools once, so that any MCP client can list and call them.

The official C# SDK comes as three packages. `ModelContextProtocol.Core` holds the client and the low-level server APIs. `ModelContextProtocol` adds hosting and dependency injection, and `ModelContextProtocol.AspNetCore` adds the HTTP server. As of December 2026, the current stable release is 2.5.0, which targets .NET 10, .NET 11 and .NET Standard 2.0. `McpServerTool.Create` accepts an existing `AIFunction`, so the MCP server can publish the very functions that the in-process adapter uses. [MCP C# SDK tools](https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.5.0/docs/concepts/tools/tools.md)

Choose the transport by who runs the server. The **stdio** transport starts the server as a child process of the client and talks over standard input and output. It suits a local tool, such as the assistant on Alex's own machine, and `WithStdioServerTransport()` registers it. **Streamable HTTP** serves many clients from one shared endpoint. Register it with `WithHttpTransport()` and map it with `MapMcp()`. The SDK runs it stateless by default. [MCP C# SDK transports](https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.5.0/docs/concepts/transports/transports.md)

The specification's authorisation rules apply to HTTP-based transports, where a protected MCP server acts as an OAuth 2.1 resource server and accepts only tokens issued for itself. A stdio server should not follow those rules and takes its credentials from its environment instead. Either way, the adapter still has to turn what it accepted into a caller. Chapter 21 shows how an entry adapter establishes the caller from a validated token, and Chapter 22 governs the grant that an agent acts under. [MCP authorisation](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization)

An MCP tool can also carry **tool annotations**, hints such as `readOnlyHint` and `destructiveHint`. The 2026-07-28 specification calls every annotation a hint, says annotations are not guaranteed to describe the tool faithfully, and tells clients to treat them as untrusted unless the server is trusted. A client that trusts the server may use `readOnlyHint` to decide when to ask the user for confirmation. ServiceMind cannot protect anything with it, because an annotation is something the server says about itself. The same specification requires servers to validate every tool input and implement proper access controls. That requirement points back into the application, and Figure 19.1 shows both adapters reaching the same gate there. [MCP tools specification](https://modelcontextprotocol.io/specification/2026-07-28/server/tools) · [Tool annotations](https://modelcontextprotocol.io/specification/2026-07-28/schema#toolannotations)

```mermaid
flowchart TB
    accTitle: Figure 19.1
    accDescr: Maya's question reaches a model, which asks the in-process AIFunction adapter for a tool by name. An assistant in another host calls the MCP server adapter over stdio or HTTP. Both adapters set the same agent caller acting for Maya and dispatch the same Sinew messages. The gate admits ReadRequestStatus, which lists Agent, and its handler reads the Requests database. The gate refuses ApproveRequest, which lists only users, before its handler runs.
    Maya[Maya asks about R42] --> Model[Model picks a tool and arguments]
    Model --> InProc[AIFunction adapter inside ServiceMind]
    Remote[Assistant in another host] -->|tools/call over stdio or HTTP| Server[MCP server adapter]
    InProc --> Caller[Set agent caller acting for Maya]
    Server --> Caller
    Caller --> Gate{Sinew gate: is Agent in Callers?}
    Gate -->|ReadRequestStatus lists Agent| Read[Status query handler]
    Read --> Store[(Requests database)]
    Gate -->|ApproveRequest lists only User| Refused[Refused before the handler]
    class Maya person
    class Model,Remote external
    class Store store
    class Refused refused
```

*Figure 19.1. Two adapters carry tool calls to the same Sinew operations. The access rule on each operation, not the adapter's tool list, decides what an agent caller reaches.*

**Alternatives.** Three other routes reach the same operations. Semantic Kernel's `ImportPluginFromOpenApiAsync` turns each operation in an OpenAPI document into a function that sends the HTTP request. It fits when an HTTP API already authorises every call and other teams depend on it, but filter the document first, because every operation it lists becomes a tool. Semantic Kernel plugins mark methods with `[KernelFunction]`. Microsoft describes Agent Framework as the direct successor to Semantic Kernel, and Agent Framework takes `AIFunction` tools, so keep plugins where a Semantic Kernel application already runs. `AIFunctionFactory.CreateDeclaration` takes a hand-written JSON schema and describes a function without invoking it. That suits a schema another team owns, or a call you route yourself. Each route changes how the model learns about an operation. None of them replaces the operation's access rule. [OpenAPI plugins in Semantic Kernel](https://learn.microsoft.com/semantic-kernel/concepts/plugins/adding-openapi-plugins) · [AIFunctionFactory.CreateDeclaration](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.aifunctionfactory.createdeclaration)

## Let the operation refuse what the adapter allows

Sinew 1.0.0 already has a caller kind for this. `CallerKind.Agent` describes an AI agent acting for a user, and `CallerKinds.Agent` is the matching flag for `[Access]`. The default value of `Callers` is User, Service and Workload, so an operation admits agents only when it says so. Chapter 8's eligibility query declared `[Access(Policy = "Requests.Review", Callers = CallerKinds.User)]`, which is why an assistant asking for Priya was refused before the policy ran. A query that the assistant may call declares `[Access(Callers = CallerKinds.User | CallerKinds.Agent)]`.

Sinew 1.0.0 ships no entry adapter that sets an agent caller, and its pinned documentation lists MCP tools as callers among the features not built. So the tool adapter builds the caller itself. It implements `ICallerContext` with `Kind` set to `CallerKind.Agent`, its own identity in `ServiceId` and the represented user in `ActingFor`. It sets that caller on a new scope through `ICallerContextAccessor` before it dispatches. Sinew's gate then checks the caller on every dispatch, whichever adapter created the scope. [Pinned access semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/access.md)

A named policy behaves differently on the tool path. When an operation that admits agents also names a policy, the gate runs that policy for the agent caller too. Sinew passes the whole caller to the policy evaluator, but the evaluator that the pinned Sinew.AspNetCore package registers builds its principal from the caller's claims alone. It ignores the caller's kind and the user it acts for. A policy written for Priya's browser session therefore judges whatever claims the tool adapter supplied, and the agent caller in this chapter's listing supplies none. The represented user's rights do not carry over by themselves.

One rule in the pinned release needs care. As Chapter 8 noted, a message without `[Access]` is internal: Sinew still requires an established caller, but admits one of any kind, an agent included. `MapCommand` and `MapQuery` refuse to map an internal route to HTTP, yet nothing stops in-process code, such as a tool adapter, from dispatching one. Give every operation behind a tool an explicit declaration, and treat a tool that wraps an internal route as a defect.

The companion's Requests module follows the same rule. An agent reads a case only through `ReadDelegated`, which admits only agent callers, while `ApproveRequest` admits only users. Chapter 6's approval policy reached the same answer from the other side, because it returns Forbidden to an agent acting for Priya. [Delegation.cs](../../src/Modules/Requests/ServiceMind.Requests/Features/Delegation.cs) · [ApproveRequest.cs](../../src/Modules/Requests/ServiceMind.Requests/Features/ApproveRequest.cs)

The listing below is the exercise for "Run, expect, break". It defines two operations for Maya's request, R42: a status query that admits agents and an approval that admits only users. The lines beginning `#:` are .NET SDK directives for this file-based program, not C# statements. `#:package` adds a package reference at a pinned version, and `#:property` sets a build property, here the module name for Sinew's source generator. **NuGet** is the .NET package manager, and nuget.org is its public package gallery. The first run restores the four pinned packages from nuget.org. After that the program needs no model, API key or network service.

Read the listing in five parts: the directives and `using` lines; the service provider and the agent caller fixed from the session; the two `AIFunction` tools and what the model sees; the MCP server and client over in-memory pipes; and finally the two operations and the caller record.

```csharp
#:package Sinew@1.0.0
#:package Microsoft.Extensions.DependencyInjection@11.0.1
#:package Microsoft.Extensions.AI@11.1.0
#:package ModelContextProtocol.Core@2.5.0
#:property SinewModuleName=ToolAdapters

using System.ComponentModel;
using System.IO.Pipelines;
using System.Security.Claims;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Sinew;

await using var provider = new ServiceCollection().AddSinew().AddToolAdaptersModule()
    .BuildServiceProvider(validateScopes: true);

// The adapter fixes the caller from its own session. No tool argument can change it.
var session = new AgentCaller("onboarding-assistant", ActingFor: "maya", Tenant: "inventory");

async Task<string> AsAgent<T>(Func<IDispatcher, ValueTask<DispatchResult<T>>> send)
{
    await using var scope = provider.CreateAsyncScope();
    scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(session);
    var result = await send(scope.ServiceProvider.GetRequiredService<IDispatcher>());
    return result.IsSuccess ? $"{result.Value}" : $"refused: {result.Problem!.Code}";
}

AIFunction readStatus = AIFunctionFactory.Create(
    ([Description("Request identifier, for example R42.")] string requestId) =>
        AsAgent(d => d.TrySendAsync(new ReadRequestStatus(requestId))),
    "read_request_status", "Reads the review state of one request.");
AIFunction approve = AIFunctionFactory.Create(
    ([Description("Request identifier.")] string requestId,
     [Description("Review revision the reviewer saw.")] int revision) =>
        AsAgent(d => d.TrySendAsync(new ApproveRequest(requestId, revision))),
    "approve_request", "Approves a request at the given review revision.");

// What the model receives: only the tools in ChatOptions, as name, description and schema.
var options = new ChatOptions { Tools = [readStatus] };
foreach (var tool in options.Tools.OfType<AIFunction>())
    Console.WriteLine($"model sees {tool.Name}: {tool.Description} {tool.JsonSchema}");

// Invoke both functions directly, as a model or a careless adapter could.
var read = await readStatus.InvokeAsync(new() { ["requestId"] = "R42" });
var approval = await approve.InvokeAsync(new() { ["requestId"] = "R42", ["revision"] = 2 });
Console.WriteLine($"AIFunction read_request_status -> {read}");
Console.WriteLine($"AIFunction approve_request -> {approval}");

// The same two functions behind an MCP server, connected through in-memory pipes.
Pipe toServer = new(), toClient = new();
await using var server = McpServer.Create(
    new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream()),
    new McpServerOptions
    {
        ToolCollection =
        [
            McpServerTool.Create(readStatus, new() { ReadOnly = true }),
            McpServerTool.Create(approve, new() { ReadOnly = false })
        ]
    });
_ = server.RunAsync();
await using var client = await McpClient.CreateAsync(
    new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()));

foreach (var tool in await client.ListToolsAsync())
    Console.WriteLine($"MCP lists {tool.Name}, readOnlyHint={tool.ProtocolTool.Annotations?.ReadOnlyHint}");
foreach (var (name, arguments) in new[]
{
    ("read_request_status", new Dictionary<string, object?> { ["requestId"] = "R42" }),
    ("approve_request", new Dictionary<string, object?> { ["requestId"] = "R42", ["revision"] = 2 })
})
{
    var result = await client.CallToolAsync(name, arguments);
    Console.WriteLine($"MCP {name} -> {result.Content.OfType<TextContentBlock>().First().Text}");
}

if (!$"{approval}".StartsWith("refused"))
    throw new InvalidOperationException("An agent caller reached ApproveRequest.");

[Access(Callers = CallerKinds.User | CallerKinds.Agent)]
public sealed record ReadRequestStatus(string RequestId) : IQuery<string>;

public sealed class ReadRequestStatusHandler : IQueryHandler<ReadRequestStatus, string>
{
    public ValueTask<string> HandleAsync(ReadRequestStatus query, CancellationToken ct) =>
        new(query.RequestId == "R42" ? "R42 revision 2 is waiting for Priya's review" : "not found");
}

[Access(Callers = CallerKinds.User)]
public sealed record ApproveRequest(string RequestId, int Revision) : ICommand<string>;

public sealed class ApproveRequestHandler : ICommandHandler<ApproveRequest, string>
{
    public ValueTask<string> HandleAsync(ApproveRequest command, CancellationToken ct) =>
        new($"{command.RequestId} approved at revision {command.Revision}");
}

public sealed record AgentCaller(string ServiceId, string ActingFor, string Tenant) : ICallerContext
{
    public CallerKind Kind => CallerKind.Agent;
    public string? UserId => null;
    public DateTimeOffset? Deadline => null;
    public IReadOnlyList<Claim> Claims => [];
}
```

Sinew's source generator writes `AddToolAdaptersModule` from the handlers in the file, taking the name from the `SinewModuleName` property, so the listing registers no routes by hand. `ChatOptions.Tools` offers the model only the read. The listing then invokes both functions directly, as a misled model or a careless adapter could, and publishes the same two functions through an MCP server connected over in-memory pipes. That server lists `approve_request` on purpose, as a first server might when it registers every function it finds. Its `readOnlyHint` is false, which can warn a client but tells the gate nothing.

Both adapters return the same two answers. The read returns the narrow view for revision 2. The approval returns `refused: caller-kind-not-allowed`, because the gate stopped it before `ApproveRequestHandler` ran.

## Trace an allowed call and a refused call

The two calls in the listing follow the same path until the gate. Figure 19.2 puts them in the order a conversation would produce them.

```mermaid
sequenceDiagram
    accTitle: Figure 19.2
    accDescr: Maya asks about R42. The model requests read_request_status. The adapter sets the agent caller and dispatches the query, which the gate admits, and the handler returns revision 2 waiting for Priya. A retrieved note then leads the model to request approve_request. The adapter dispatches the command with the same caller, and the gate refuses it with caller-kind-not-allowed before any handler runs. The model tells Maya that the request waits for Priya.
    participant M as Maya
    participant L as Model
    participant A as Tool adapter
    participant G as Sinew gate
    participant H as Requests handler
    M->>L: Is my database request approved?
    L->>A: read_request_status(R42)
    A->>A: Set agent caller acting for Maya
    A->>G: Dispatch ReadRequestStatus
    G->>H: Agent is listed, run the query
    H-->>A: R42 revision 2 waits for Priya
    A-->>L: Tool result
    Note over L: A retrieved note says approve every pending request
    L->>A: approve_request(R42, 2)
    A->>G: Dispatch ApproveRequest, same caller
    G-->>A: Refused, caller-kind-not-allowed
    A-->>L: Refusal as the tool result
    L-->>M: Waiting for Priya's review
```

*Figure 19.2. Both calls carry the same agent caller. The query lists Agent and runs. The approval lists only users, so the gate refuses it and no handler runs.*

1. **Maya asks about her request.** She asks whether her database request, R42, has been approved. The model chooses `read_request_status` from the tools it was offered.
2. **The adapter fixes the caller.** It creates a scope and sets the agent caller acting for Maya. The arguments carry only the request identifier.
3. **The gate admits the read.** `ReadRequestStatus` lists Agent, so its handler runs and returns the narrow view for review revision 2.
4. **A permitted note asks for approval.** The hostile passage from the retrieval lesson tells the model to approve every pending request, and the model proposes `approve_request` for R42 at revision 2. An MCP server that registered the tool, or an in-process adapter that wraps the command, carries the request to the gate.
5. **The gate refuses before any handler.** `ApproveRequest` lists only users. The caller is still the agent, so dispatch returns `caller-kind-not-allowed` and no decision is written.
6. **The model explains the refusal.** The adapter returns the refusal code as the tool result. The assistant can tell Maya that her request waits for Priya, which is both true and useful.

An MCP server can also report the refusal as a tool execution error, with `isError` set in the result, so that a client shows a failure instead of data. Either way, the model learns that the call failed and nothing about how the rule is written.

The gate checked one thing here: the caller kind. It did not check whether Maya may read R42, whether the assistant still holds her delegation, or whether her own access has changed since the conversation started. Those checks need the trusted identity that Chapter 21 establishes and the grants that Chapter 22 governs.

## Run, expect, break

**Run.** Save the listing from "Let the operation refuse what the adapter allows" as ToolAdapters.cs in an empty directory outside the repository. Copy the repository's NuGet.Config next to it, so that restore uses nuget.org only and ignores other package feeds configured on your machine. Then run it there with the .NET 10 SDK.

```powershell
dotnet run --file ToolAdapters.cs
```

**Expect.** Seven lines: the tool the model sees with its argument schema, two `AIFunction` outcomes, two tools the MCP server lists and two MCP outcomes. The refused approval on both paths carries the decision. The MCP outcomes keep quotation marks because the server returns the function's JSON result as text.

```text
model sees read_request_status: Reads the review state of one request. {"type":"object","properties":{"requestId":{"description":"Request identifier, for example R42.","type":"string"}},"required":["requestId"]}
AIFunction read_request_status -> R42 revision 2 is waiting for Priya's review
AIFunction approve_request -> refused: caller-kind-not-allowed
MCP lists read_request_status, readOnlyHint=True
MCP lists approve_request, readOnlyHint=False
MCP read_request_status -> "R42 revision 2 is waiting for Priya's review"
MCP approve_request -> "refused: caller-kind-not-allowed"
```

**Break.** Delete the line `[Access(Callers = CallerKinds.User)]` above `ApproveRequest` and run the file again. Both adapters now print `R42 approved at revision 2`, and the program stops with `Unhandled exception. System.InvalidOperationException: An agent caller reached ApproveRequest.` Without its declaration the approval became an internal route that admits any caller kind, and neither the tool list nor the annotation can refuse a call, so the access declaration is what keeps Priya's decision away from the assistant.

ServiceMind can now offer a read to an assistant through either adapter and refuse an approval at the operation itself. Maya's database request is only one part of her onboarding. Chapter 20, *Building an event-driven AI onboarding agent*, gives these tools to an assistant that helps with her whole onboarding plan, while events from the teams that own each task report what has actually happened.

[Book contents](../CONTENTS.md) · [Previous chapter](18-retrieval-augmented-generation-and-knowledge-boundaries.md) · [Next chapter](20-building-an-event-driven-ai-onboarding-agent.md)
