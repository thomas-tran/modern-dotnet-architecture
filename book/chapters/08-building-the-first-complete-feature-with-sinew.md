# Chapter 8. Building the first complete feature with Sinew

Take the same seven-day ticket from the browser lab and change just the caller. Priya asks as a manager and gets an eligibility decision. An assistant asking on her behalf gets a refusal. If you put a breakpoint on the first line of the duration rule, which request should reach it?

Only Priya’s. Following the assistant’s request until it stops is a way to see what Sinew contributes to this slice. Following Priya’s one step further shows which decision still belongs to ServiceMind.

Sinew provides the dispatch mechanism for this path. An **application message** is the typed input, the handler from Chapter 2 executes the operation, and **registration** makes that relationship available to the running application. The following source uses .NET 10 and Sinew 1.0.0.

## Define the execution vocabulary

CheckEligibility is a query, as Chapter 2 introduced it: it takes ticket text and returns an advisory Decision. A command asks an owner to do work, as Chapter 3 defined it. Chapter 5 sent one, SubmitRequest, through Sinew's dispatcher to save Maya's ticket, without opening up the dispatch path. This chapter opens it and assembles the query path step by step. Chapter 9 then makes approval a command whose saved result must withstand competing writers.

A **pipeline** is the ordered processing around handler execution. Access checks can stop a call before the handler runs. The handler remains responsible for its application behaviour. The caller context from Chapter 2 carries trusted information about the actor invoking the operation, such as caller kind, user identity and tenant.

An **entry adapter** translates an incoming interaction into that application context and message. The HTTP endpoint is one adapter. An agent tool could be another. Each needs an appropriate way to establish identity before dispatching the operation.

A **source generator** produces C# during compilation from declarations in the project. The generated module registration connects the known query and handler to the runtime. The host invokes that registration at startup. A later HTTP request uses the configured dispatcher. Compilation, startup and request execution are three different stages.

## Why Sinew, and what you would use instead

Sinew is maintained by this book's author, so judge it by what it does here rather than by its place in the book.

ServiceMind needs four things from one library: typed in-process dispatch, an access rule on every message that is checked on every path into the handler, a transactional outbox and inbox (Chapters 12 and 13 build them), and Native AOT compatibility. Sinew 1.0.0 provides all four under the Apache-2.0 licence. Its routing is generated at build time, so a missing handler is a compile error rather than a failure in production. It sends messages over RabbitMQ, Azure Service Bus and Azure Storage Queues. [Sinew 1.0.0 overview](https://github.com/thomas-tran/sinew/blob/v1.0.0/README.md)

| Library | What it gives you | Licence (December 2026) | Prefer it when |
| --- | --- | --- | --- |
| [MediatR](https://www.jimmybogard.com/automapper-and-mediatr-commercial-editions-launch-today/) | In-process dispatch, with handlers found by scanning assemblies at startup | Commercial from version 13; free below USD 5 million gross annual revenue | Your code already uses it and the licence suits you |
| [Mediator](https://github.com/martinothamar/Mediator) | MediatR-style in-process dispatch generated at build time, with Native AOT support | MIT | You need in-process dispatch only |
| [Wolverine](https://github.com/JasperFx/wolverine) | In-process and remote messaging with a transactional inbox and outbox | MIT | You want a broader, longer-established messaging framework |
| [MassTransit](https://www.nuget.org/packages/MassTransit) | Messaging over many transports, with sagas for long-running processes and an outbox | Version 9 is commercial; earlier versions remain open source | You need its transports and saga tooling and accept the licence |
| [NServiceBus](https://particular.net/licensing) | Messaging with an outbox, sagas and operational tooling | Commercial, with a free tier for small workloads and a small-business programme | You want vendor support and its operational tooling |
| [Brighter](https://github.com/BrighterCommand/Brighter), [CAP](https://github.com/dotnetcore/CAP) | Command dispatch or event publishing with an outbox, over many transports including Kafka | MIT | You need a transport Sinew does not offer |

Two questions decide most choices. The first is where caller access lives. This chapter puts it on the message, so an HTTP request, a queue delivery and an agent tool all meet the same rule. With another library, keep the rule in ASP.NET Core authorisation and check that every message consumer applies it too, because a delivery from a queue arrives without an HTTP request.

The second is maturity. Sinew is new, and its documentation states its limits. The relay, the component that sends saved outgoing messages, polls the outbox. The RabbitMQ adapter was verified against a single broker container, not a cluster or a managed broker. The Azure Service Bus adapter has run against the emulator, not a real namespace. A team that needs a long production record, Kafka or vendor support should weigh that above the convenience of one library. [Pinned relay limits](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/concepts/relay.md) · [Pinned Azure Service Bus status](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/transports/azure-service-bus.md)

If you are moving from MediatR, the `Sinew.Compat.MediatR` package lets you switch one project at a time while existing calls keep their shape. [Compatibility package source](https://github.com/thomas-tran/sinew/tree/v1.0.0/src/Sinew.Compat.MediatR)

## Translate the HTTP boundary

The eligibility API from Chapter 2 uses the Minimal API style that Chapter 5 met in the Requests module: the host registers each HTTP endpoint directly. **Binding** turns the request body into an input object; **serialisation** turns the result into response bytes.

The endpoint owns that translation. It must preserve the status and reason meanings observed in Chapter 2 while supplying the trusted context used by dispatch.

## Define the contract before registration

The operation accepts ticket text and returns a Decision. The query declaration names both its result and its access requirements.

```csharp
[Access(Policy = "Requests.Review", Callers = CallerKinds.User)]
public sealed record CheckEligibility(string Ticket) : IQuery<Decision>;

public sealed class EligibilityHandler : IQueryHandler<CheckEligibility, Decision>
{
    public ValueTask<Decision> HandleAsync(CheckEligibility query, CancellationToken ct) =>
        new(RequestPolicy.Evaluate(query.Ticket));
}
```

The square-bracketed Access declaration is the C# attribute that Chapter 5 met on SubmitRequest: metadata attached to the operation type. Sinew reads that declaration when generating and executing the route. IQuery<Decision> names the result type that dispatch must return.

The typed query gives the compiler a relationship between input and result. The handler has one job: apply the catalogue rule to the ticket. It returns a completed ValueTask, a .NET result container that also supports asynchronous completion. This calculation performs no **input/output**, or **I/O**, such as waiting for a database or network response. The cancellation token is part of the handler contract so an implementation with cancellable work can honour the caller’s request.

The access attribute permits user callers that satisfy Requests.Review. An agent acting for a user remains an agent and therefore fails the caller-kind restriction. The named policy supplies a second check. In the lab, an employee and a manager have the same caller kind but different synthetic user IDs.

Read the actual declaration when discussing access. In the pinned Sinew release, a route without Access is internal and permits any established caller context. Explicit declarations and resource rules are therefore important. The framework trusts the caller context established by application code. Protecting that construction is the application’s responsibility. [Pinned access behaviour](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/access.md)

## Assemble the host

The application starts with ASP.NET Core’s slim web builder. It selects a loopback URL unless configuration supplies another address. It adds generated JSON metadata, registers a policy evaluator and registers the generated Sinew module.

```csharp
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, LabJson.Default));
builder.Services.AddSingleton<IAccessPolicyEvaluator, LabPolicies>();
builder.Services.AddSinew().AddEligibilityModule();
```

The first registration configures HTTP JSON handling for the application’s known payload types. The second supplies the implementation behind the named access policy. The final call brings in Sinew and the generated registrations for the eligibility module.

Registration and execution happen at different times, as Figure 8.1 shows. During compilation the generator can identify declared messages and handlers and emit registration code. At startup the host calls that generated registration. During an individual request the dispatcher uses the registered route and the current caller to invoke the operation.

```mermaid
flowchart TB
    accTitle: Figure 8.1
    accDescr: Compilation turns query and handler declarations into generated registration. Startup uses that registration to configure the dispatcher. Later, the HTTP request and caller context enter that dispatcher and reach EligibilityHandler when permitted.
    Source[Query and handler source] --> Compiler[Compilation and generators]
    Compiler --> Module[Generated module registration]
    Module --> Host[Host startup]
    Host --> Routes[Configured dispatcher]
    Request[HTTP request and caller context] --> Routes
    Routes --> Handler[EligibilityHandler]
```

*Figure 8.1. Generated registration connects build-time declarations to the running dispatcher. The HTTP request arrives after startup. It supplies data and caller context to an already configured route.*

This distinction helps diagnose failures. A missing registration is a composition issue. An unexpected business result is a rule or input issue. A caller denial is an access-path issue. Editing the business rule to fix a registration problem introduces another change without explaining the original failure.

## Establish a caller at the entry boundary

The lab’s HTTP model has Actor and Ticket fields. The actor is a simulation control that produces one of three caller contexts. It is useful for a reproducible lesson because the reader can change only the actor while keeping the ticket constant.

A deployed endpoint must obtain caller identity from verified authentication. A request body cannot establish that the caller is a manager. Keep this difference visible when adapting the code. The synthetic adapter is contained in LabCaller.cs, and the browser labels describe the scenario being simulated. [Caller adapter and policy](../../src/ServiceMind.Eligibility/LabCaller.cs)

The lab policy evaluator allows Requests.Review only when the synthetic UserId is manager. Its result is deliberately narrow. A durable approval also needs tenant, assignment, requester and revision facts, as developed in Chapters 6 and 9.

Suppose a developer constructs a context with the manager’s ID for every request to make a demonstration pass. Sinew will evaluate the context it receives. It cannot discover that the adapter misidentified the caller. This is why policy tests and entry-adapter tests cover different responsibilities.

## Translate the request into the query

The endpoint first obtains a synthetic caller and checks the input. An unknown actor, blank ticket or ticket longer than 1,000 characters returns an invalid-input result. After those checks it sets the scoped caller context and dispatches CheckEligibility.

```csharp
context.Set(caller);
var result = await dispatcher.TrySendAsync(new CheckEligibility(scenario.Ticket), ct);
if (result.IsSuccess)
    return Results.Ok(result.Value!);

return result.Failure == FailureKind.Denied
    ? Results.Json(new Decision("denied", result.Problem!.Code), LabJson.Default.Decision, statusCode: 403)
    : Results.StatusCode(500);
```

This excerpt begins after validation, so caller and ticket have already been checked. TrySendAsync returns a dispatch result that the HTTP adapter can map. A successful dispatch contains the handler’s Decision. A denied dispatch becomes HTTP 403. An unexpected dispatch failure becomes HTTP 500.

Two different notions of success appear here. The dispatcher can successfully run the rule and obtain outside-policy. That is a successful query with a negative business verdict. The HTTP 200 says the operation returned its answer. The body tells the caller what that answer means.

This mapping is part of the public contract. A client should inspect status and reason together. If the endpoint returned HTTP 403 for every unfavourable duration, the client would have difficulty distinguishing a resource limit from missing permission to ask.

## Follow one authorised invocation

Figure 8.2 follows one request from the browser through the endpoint and dispatch, with both access outcomes.

```mermaid
sequenceDiagram
    accTitle: Figure 8.2
    accDescr: The endpoint validates input and establishes the caller before sending CheckEligibility. Sinew checks caller kind and policy. Denial returns from dispatch without running the handler. An allowed call runs RequestPolicy and returns its advisory answer through the endpoint.
    participant B as Browser
    participant E as HTTP endpoint
    participant D as Sinew dispatch
    participant H as Eligibility handler
    B->>E: Manager and seven-day ticket
    E->>E: Validate input and set scoped caller
    E->>D: TrySendAsync CheckEligibility
    D->>D: Check caller kind and named policy
    alt Access denied
        D-->>E: Classified denial
    else Access allowed
        D->>H: HandleAsync
        H->>H: Call shared RequestPolicy
        H-->>D: Advisory Decision
        D-->>E: Successful dispatch
    end
    E-->>B: HTTP status and body
```

*Figure 8.2. The endpoint supplies context before dispatch. The policy check precedes handler execution. Only the rule determines the advisory duration verdict.*

Change only the actor to employee. The named evaluator denies and the handler is not reached. Change the actor to agent. The caller-kind check stops the request earlier. The outward reasons differ, so the test runner can identify the first failed check.

The evaluator’s private denial reason and the dispatch problem code also differ. LabPolicies supplies reviewer-required, while this endpoint returns the dispatch-level policy-denied. Read the mapping before assuming a string from the evaluator must appear in the HTTP body. Stable public reasons let the client handle known conditions without exposing every internal detail.

## Read the deterministic catalogue rule

The rule accepts a narrow line such as Development database for 7 days. It uses a generated regular expression to capture a numeric duration and returns one of three advisory statuses.

| Input | Rule result | Meaning in this feature |
| --- | --- | --- |
| Development database for 7 days | eligible | The parsed duration is within the limit. A separate manager decision is still required. |
| Development database for 8 days | outside-policy | The line is recognised, but its duration exceeds the limit. |
| A database until sprint end | manual-review | The fixture cannot establish complete terms from this wording. |

The generated regex recognises a format. It does not understand a conversation. If a ticket says seven days and then corrects itself to three, extracting the first number would be unsafe. The fixture sends unfamiliar wording for review instead of inventing a duration.

Later, a local model can propose a structured interpretation. The application still validates the selected catalogue item and duration, and it binds the suggestion to the input version. Keeping the rule separate from the extractor makes it possible to change language recognition without changing resource policy. [Catalogue rule source](../../src/ServiceMind.Eligibility/Core/RequestPolicy.cs)

## Keep serialisation explicit

The HTTP contract uses a Scenario input and a Decision result. The application declares them to System.Text.Json through a generated context.

```csharp
[JsonSourceGenerationOptions(System.Text.Json.JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Scenario))]
[JsonSerializable(typeof(Decision))]
internal partial class LabJson : JsonSerializerContext;
```

The metadata gives the serialiser known types at build time. Registering it with the HTTP JSON options covers normal binding and results that use those options. The explicit 403 response also receives LabJson.Default.Decision when it writes the body.

That extra branch is worth inspecting. A handler-only test never serialises a denied response. A test that sends only a manager’s valid request can miss a serialisation error in the 403 path. The published-executable checks therefore include denials and invalid input as well as the favourable result.

Generated JSON metadata and generated dispatch support different responsibilities. The first describes payloads crossing the HTTP boundary. The second connects application messages to handlers. Native AOT increases the importance of identifying both paths, and Chapter 32 examines their compatibility and runtime trade-offs. [System.Text.Json source generation](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation)

## Assemble the feature in deliberate steps

The companion source lets you reconstruct this feature in a scratch directory or review an existing implementation in the same order. Keep each responsibility small enough to explain before adding the next.

The project file uses the web SDK, which supplies ASP.NET Core. It references Sinew and enables Native AOT, but names no package version or target framework. Inside the repository, Directory.Packages.props pins Sinew 1.0.0, and Directory.Build.props targets net10.0 with implicit usings and nullable reference types. In a scratch directory outside the repository, add `<TargetFramework>net10.0</TargetFramework>`, `<ImplicitUsings>enable</ImplicitUsings>` and `<Nullable>enable</Nullable>` to the project's PropertyGroup, and `Version="1.0.0"` to the Sinew PackageReference. [Project file](../../src/ServiceMind.Eligibility/ServiceMind.Eligibility.csproj) · [Repository build settings](../../Directory.Build.props)

1. **Define the output.** Start with the Decision record in RequestPolicy.cs. Name the two fields Status and Reason. These values belong to an advisory response, so leave out mutable case state and reviewer identity.
2. **Implement the calculation.** Add the generated regex and Evaluate method. Work through recognised seven-day input, recognised eight-day input and unfamiliar wording. The method returns a Decision for each and has no web or Sinew dependency.
3. **Add the typed operation.** Put CheckEligibility and its handler in Features/CheckEligibility.cs. Declare the result type through IQuery and connect the handler to the calculation. The access attribute belongs here so another dispatching entry point encounters the same operation requirements.
4. **Supply the lab identity boundary.** Add LabCaller and LabPolicies. Keep the actor selector confined to this development exercise. Establish what each caller represents before wiring the endpoint.
5. **Compose and map.** In Program.cs register the module, policy evaluator and JSON context. Map the endpoint, validate the input and set context before dispatch. Verify both the success and denial response branches.
6. **Add the browser and run the contract.** LabPage presents the scenarios using the same endpoint an HTTP client can invoke. Once the form is available, exercise the public route through the browser and the executable runner.

If reconstructing the example, use the complete linked files together. Their shared namespace and generated registration name are part of the working project. A project or namespace rename requires checking the generated module name and its registration. Copying only the handler cannot supply the host, identity adapter or serialiser metadata.

### Inspect what compilation produced

You can make the generated sources visible in a repository-level artifacts directory. From the repository root, run the commands below. The output path is outside the source project, so the emitted files do not become additional source inputs on the next build.

```powershell
$generated = Join-Path (Get-Location) 'artifacts/generated-eligibility'
dotnet build src/ServiceMind.Eligibility -c Release -p:EmitCompilerGeneratedFiles=true "-p:CompilerGeneratedFilesOutputPath=$generated"
Get-ChildItem -LiteralPath $generated -Recurse -Filter '*.cs' | Select-Object -ExpandProperty FullName
```

Open the generated Sinew files and locate CheckEligibility or EligibilityHandler. Follow the connection between the message and handler, then return to AddEligibilityModule in Program.cs. Generated code is an implementation aid to inspect when diagnosing registration. Keep the hand-authored declaration as the place to change the operation.

The same output directory contains generated JSON and regular-expression code where the relevant generators emit it. Identify each generator’s responsibility. A serialiser context describes payloads. The regex implements matching. Sinew connects application operations. Seeing them in one build helps explain how a small .NET feature can use source generation without making all generated code serve the same purpose.

## Verify the assembled route

Run the development host from the repository root using the Chapter 2 command, then repeat its public contract cases after changing composition. Keep the exact ticket constant while changing the caller. A direct calculation cannot establish that the configured dispatcher denied the employee or agent.

Inspect one permitted request against the generated route and one denied request against its access declaration. Confirm that denied execution never reaches the handler. This connects the earlier browser observation to the implementation assembled here.

The reviewer restriction is a teaching contract for this query. A later employee-facing query would need its own declared access and resource policy.

The browser observations from Chapter 2 now have implementation locations. Input validation belongs to the endpoint. Caller-kind and named-policy denial belong to dispatch. The duration verdict belongs to the handler's shared rule.

Run the normal entry-path cases after changing registration or caller construction. A passing direct rule test cannot establish that the dispatcher enforced access. Chapter 32 publishes this same host in two forms and checks their public behaviour before measuring startup. Keep native-compilation commands and prerequisites with that runtime decision.

## Review a change to access

A product owner now asks the assistant to read status for Maya’s case. Avoid simply adding Agent to every query’s caller kinds. Define a status operation with its own narrow projection and resource rule. The assistant may read only the allowed case on behalf of a currently authorised user.

A **route manifest** is a generated inventory of supported routes and their declared access settings. A continuous integration (CI) check can compare that inventory between revisions to make changes visible in review. It cannot establish that an arbitrary resource policy is correct. Pair the declaration review with direct calls attempting another case, another tenant and the same call after revocation. The pinned manifest tooling documents the route subset it can inspect. [Manifest and CI gate](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/manifest.md)

## Understand lifetimes and cancellation in the request path

The policy evaluator is registered as a singleton because the lab implementation uses no mutable request state. It receives the caller as a method argument. Storing the current caller in a singleton evaluator field would let concurrent requests influence one another. A small demo can conceal that bug until two clients arrive together.

The caller accessor supplies the context used for this dispatch. Set it only after validating and constructing the current identity. A handler should use the context established by the trusted adapter rather than accepting a user ID from its own payload and treating that as authority. The same rule applies when another adapter later supplies a tool invocation.

Cancellation is also a boundary contract. The endpoint passes its token to dispatch, and the handler receives it. This calculation completes synchronously, so it has no long-running resource to interrupt. A future handler performing I/O should pass cancellation through to the appropriate operations and still account for uncertain completion. Cancelling an HTTP wait cannot guarantee that a remote provider did nothing.

That distinction becomes critical when approval is durable. Once the decision has committed, a closed browser does not erase it. Retrying the HTTP call needs the expected revision from Chapter 9 and the receipt that Chapter 11 designs. A cancellation token helps manage execution. The business cancellation command changes a case’s state. Treat those as different operations with different evidence.

## Review a framework change

When upgrading Sinew, keep the public contract cases fixed initially. Compilation checks the source signatures and generated registration; entry-path tests check the composed behaviour.

Inspect caller handling, failure mapping and route-manifest changes before changing expected output. A new internal denial code may require a deliberate public mapping. Silently changing a test can conceal a client-visible contract change.

## Exercise the generated boundary

Return to the breakpoint from the opening. For the manager, trace from the HTTP adapter to CheckEligibility, the generated registration, the handler and finally the duration rule. For the assistant, stop at the caller-kind check. For an employee, continue past that check to the reviewer policy. Both denied requests can end at HTTP 403 through different decisions. In the emitted source and declarations, identify the type that selects the handler and the declaration that restricts its callers. Then explain why editing the duration limit cannot make an assistant eligible to invoke the query.

## Run, expect, break

**Run.** Keep the Requests host from Chapter 5 running on `artifacts/reader-r42.db`, with Maya's case R42 pending at revision 1. If you stopped it, start it again from the repository root with `dotnet run --project src/Hosts/ServiceMind.Requests.Api -- --database artifacts/reader-r42.db`; the saved case survives. Its ReadRequest query declares `[Access(Callers = CallerKinds.User)]`, the same caller-kind restriction that CheckEligibility carries. In the second terminal, read the case as Priya.

```powershell
$base = 'http://127.0.0.1:5081/requests'
Invoke-RestMethod "$base/R42" -Headers @{ 'X-Lab-Actor' = 'priya' }
```

**Expect.** Dispatch admits a user caller, so the handler returns the case. Among its seven fields:

```text
state       : pending-review
revision    : 1
days        : 7
```

**Break.** Change `priya` to `assistant` and run the read again. The host answers HTTP 403. Its problem details body ends with `"reason":"caller-kind-not-allowed"}`, the dispatch problem code rather than a handler result. Priya read the same case a moment earlier, so the refusal says nothing about R42: the declared caller kind stopped the query before the handler opened the store. Use the exercise above to find that check in the generated route.

The executable feature now has an inspectable path from declaration to public result. Chapter 9, *Modelling business rules, approvals and concurrency*, changes the outcome from a calculated answer to a saved human decision, where competing writers must be handled at commitment.

[Book contents](../CONTENTS.md) · [Previous chapter](07-designing-a-modular-monolith.md) · [Next chapter](09-modelling-business-rules-approvals-and-concurrency.md)
