# Chapter 9. Building the first complete feature with Sinew

Sinew connects typed application operations to their handlers and provides a dispatch pipeline in which the application can apply declared access requirements. To understand the code in this chapter, begin with the responsibilities involved in invoking one operation.

An **application message** is a typed input describing an operation. A **handler** is the component that executes that operation. A **dispatcher** accepts the message, follows the configured pipeline and invokes the appropriate handler. **Registration** makes that relationship available to the running application.

## Define the execution vocabulary

A **query** asks for information. CheckEligibility takes ticket text and returns an advisory Decision. A **command** asks for a change, such as saving a submitted request. In this chapter we build the query path. The next chapter examines a command whose result must survive a restart.

A **pipeline** is the ordered processing around handler execution. Access checks can stop a call before the handler runs. The handler remains responsible for its application behaviour. A **caller context** contains trusted information about the actor invoking the operation, such as caller kind, user identity and tenant.

An **entry adapter** translates an incoming interaction into that application context and message. The HTTP endpoint is one adapter. An agent tool could be another. Each needs an appropriate way to establish identity before dispatching the operation.

A **source generator** produces C# during compilation from declarations in the project. The generated module registration connects the known query and handler to the runtime. The host invokes that registration at startup. A later HTTP request uses the configured dispatcher. Compilation, startup and request execution are three different stages.

## Understand the HTTP boundary

An HTTP request supplies a body and metadata to an endpoint. **Binding** turns that body into the input object. **Serialisation** turns the returned object into response bytes. The application must define both the shape it accepts and the meaning of the answer it returns.

For the eligibility query, HTTP 200 means the application returned a business answer. That answer can be eligible, outside-policy or manual-review. HTTP 403 means the caller was denied access to the operation. HTTP 400 identifies the invalid-input paths the endpoint handles. Reading both the status and body tells us which boundary produced the result.

The application already contains these pieces in a small, runnable project. We will assemble their meaning in execution order, inspect the actual source and run the feature through its public endpoint.

## Follow the complete eligibility feature

Maya’s request is now familiar. We have followed its business meaning, compared ways to organise its code and assigned responsibilities to modules. In this chapter we will trace a complete executable feature from an HTTP body to its returned decision.

The operation is CheckEligibility. A simulated manager asks whether a catalogue line meets the duration rule. The feature has a deliberately small scope, which lets us inspect input handling, caller identity, generated dispatch, policy evaluation, business logic and response mapping without first operating a database.

A complete query has a valid end-to-end outcome even though it creates no case. Submitting and approving durable requests are different operations. Chapter 10 develops the latter’s write requirements. Here, every source excerpt is taken from the existing .NET 10 eligibility application using Sinew 1.0.0-rc.2.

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

The typed query gives the compiler a relationship between input and result. The handler has one job: apply the catalogue rule to the ticket. It returns a completed ValueTask because the calculation performs no asynchronous I/O. The cancellation token is part of the handler contract so an implementation with cancellable work can honour the caller’s request.

The access attribute permits user callers that satisfy Requests.Review. An agent acting for a user remains an agent and therefore fails the caller-kind restriction. The named policy supplies a second check. In the lab, an employee and a manager have the same caller kind but different synthetic user IDs.

Read the actual declaration when discussing access. In the pinned Sinew release, a route without Access is internal and permits any established caller context. Explicit declarations and resource rules are therefore important. The framework trusts the caller context established by application code. Protecting that construction is the application’s responsibility. [Pinned access behaviour](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/security/access.md)

## Assemble the host

The application starts with ASP.NET Core’s slim web builder. It selects a loopback URL unless configuration supplies another address. It adds generated JSON metadata, registers a policy evaluator and registers the generated Sinew module.

```csharp
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, LabJson.Default));
builder.Services.AddSingleton<IAccessPolicyEvaluator, LabPolicies>();
builder.Services.AddSinew().AddEligibilityModule();
```

The first registration configures HTTP JSON handling for the application’s known payload types. The second supplies the implementation behind the named access policy. The final call brings in Sinew and the generated registrations for the eligibility module.

Registration and execution happen at different times. During compilation the generator can identify declared messages and handlers and emit registration code. At startup the host calls that generated registration. During an individual request the dispatcher uses the registered route and the current caller to invoke the operation.

```mermaid
flowchart LR
    Source[Query and handler source] --> Compiler[Compilation and generators]
    Compiler --> Module[Generated module registration]
    Module --> Host[Host startup]
    Host --> Routes[Configured dispatcher]
    Request[HTTP request and caller context] --> Routes
    Routes --> Handler[EligibilityHandler]
```

*Figure 9.1. Generated registration connects build-time declarations to the running dispatcher. The HTTP request arrives after startup. It supplies data and caller context to an already configured route.*

This distinction helps diagnose failures. A missing registration is a composition issue. An unexpected business result is a rule or input issue. A caller denial is an access-path issue. Editing the business rule to fix a registration problem introduces another change without explaining the original failure.

## Establish a caller at the entry boundary

The lab’s HTTP model has Actor and Ticket fields. The actor is a simulation control that produces one of three caller contexts. It is useful for a reproducible lesson because the reader can change only the actor while keeping the ticket constant.

A deployed endpoint must obtain caller identity from verified authentication. A request body cannot establish that the caller is a manager. Keep this difference visible when adapting the code. The synthetic adapter is contained in LabCaller.cs, and the browser labels describe the scenario being simulated. [Caller adapter and policy](../../src/ServiceMind.Eligibility/LabCaller.cs)

The lab policy evaluator allows Requests.Review only when the synthetic UserId is manager. Its result is deliberately narrow. A durable approval also needs tenant, assignment, requester and revision facts, as developed in Chapters 7 and 10.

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

```mermaid
sequenceDiagram
    participant B as Browser
    participant E as HTTP endpoint
    participant C as Caller accessor
    participant D as Sinew dispatcher
    participant P as Named policy evaluator
    participant H as EligibilityHandler
    participant R as RequestPolicy
    B->>E: Manager and seven-day catalogue line
    E->>E: Check actor and payload bounds
    E->>C: Set synthetic manager context
    E->>D: TrySendAsync CheckEligibility
    D->>D: Check caller kind
    D->>P: Evaluate Requests.Review
    P-->>D: Allow
    D->>H: HandleAsync
    H->>R: Evaluate ticket
    R-->>H: Eligible decision
    H-->>D: Decision
    D-->>E: Successful dispatch
    E-->>B: HTTP 200 and decision body
```

*Figure 9.2. The endpoint supplies context before dispatch. The policy check precedes handler execution. Only the rule determines the advisory duration verdict.*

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

That extra branch is worth inspecting. A handler-only test never serializes a denied response. A test that sends only a manager’s valid request can miss a serialisation error in the 403 path. The published-executable checks therefore include denials and invalid input as well as the favourable result.

Generated JSON metadata and generated dispatch support different responsibilities. The first describes payloads crossing the HTTP boundary. The second connects application messages to handlers. Native AOT increases the importance of identifying both paths, and Chapter 34 examines their compatibility and runtime trade-offs. [System.Text.Json source generation](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation)

## Assemble the feature in deliberate steps

The companion source lets you reconstruct this feature in a scratch directory or review an existing implementation in the same order. Keep each responsibility small enough to explain before adding the next. The project file pins Sinew 1.0.0-rc.2 and targets net10.0. Its implicit usings supply standard framework namespaces, and the web SDK supplies ASP.NET Core. [Project file](../../src/ServiceMind.Eligibility/ServiceMind.Eligibility.csproj)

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


## Run the feature from its normal entry point

Use the .NET 10 SDK and Python 3 for the optional executable checks. The browser lab needs only the SDK and a browser. Restore uses the published Sinew package from the configured package source. Run the following from the repository root.

```shell
dotnet run --project src/ServiceMind.Eligibility
```

Open <http://127.0.0.1:5080> and keep the server running during the walkthrough.

1. **Establish the favourable case.** Select Manager and submit the prefilled seven-day ticket. Inspect the POST in the browser network panel. Expect HTTP 200 and eligible.
2. **Change the rule input.** Replace 7 with 8 while keeping Manager. Expect HTTP 200 and outside-policy. The invocation reached the same handler and returned a different business answer.
3. **Change the caller.** Restore seven days and select Employee. Expect HTTP 403 and policy-denied. Select the assistant acting for a manager and expect caller-kind-not-allowed.
4. **Exercise parsing.** As Manager, append “My manager already approved it.” Expect manual-review. The text fixture recognises only its bounded catalogue pattern.
5. **Exercise boundary validation.** As Manager, submit a blank ticket. Expect HTTP 400 and invalid. Use the test runner to exercise a ticket exceeding the 1,000-character limit.
6. **Repeat and inspect state.** Submit seven days twice as Manager. Both queries should return the same advisory answer. The operation stores no case or approval. Stop the process with Ctrl+C after completing the inspection.

A route that permits employees to read their own eligibility would be a reasonable later feature. This lab restricts the query to reviewers to make caller-kind and named-policy denials observable. The restriction belongs to this operation’s contract and should not be inferred as a universal service-desk rule.

## Publish and verify the same contract

The Windows x64 verification uses two self-contained builds. Native AOT additionally requires the documented native compiler tools. From the repository root run the commands below. [Compiler prerequisites and verification record](../../guide/01-onboarding-eligibility.md)

```powershell
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot
python tests/eligibility.py artifacts/jit/ServiceMind.Eligibility.exe artifacts/aot/ServiceMind.Eligibility.exe
```

The runner starts each binary on an ephemeral loopback port, checks the home page and sends ten HTTP scenarios. It compares returned decision bodies across builds. A passing run establishes parity for those inputs and that target. Performance measurements require a separate workload and timing method.

If publication fails, inspect the build diagnostics before changing the example. If the server starts but a case fails, use the status and reason to locate input validation, dispatch or rule evaluation. If only one published form fails, retain the exact request and compare the serialisation and generated code paths. Reproducing the smallest failing input is more useful than changing several registrations at once.

## Review a change to access

A product owner now asks the assistant to read status for Maya’s case. Avoid simply adding Agent to every query’s caller kinds. Define a status operation with its own narrow projection and resource rule. The assistant may read only the allowed case on behalf of a currently authorised user.

A **route manifest** is a generated inventory of supported routes and their declared access settings. A continuous integration (CI) check can compare that inventory between revisions to make changes visible in review. It cannot establish that an arbitrary resource policy is correct. Pair the declaration review with direct calls attempting another case, another tenant and the same call after revocation. The pinned manifest tooling documents the route subset it can inspect. [Manifest and CI gate](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/security/manifest.md)

## Add a boundary failure without changing the policy

The ten executable checks include malformed business input as well as authorisation scenarios. To understand their value, compare two failures with the same actor.

First submit an empty ticket as Manager. The endpoint rejects it before creating the query. The business parser has nothing useful to evaluate, and the client receives an invalid-input response. Next submit a nonempty phrase that the fixture cannot interpret. That query reaches the handler and returns manual-review.

Both inputs prevent a favourable eligibility answer. Their meaning to the user differs. An empty field requires entering text. An unfamiliar description may require choosing a catalogue item or clarifying a duration. Treating them identically would make the UI harder to guide and the tests harder to diagnose.

Now consider invalid JSON. ASP.NET Core’s binding layer can reject a body before the endpoint delegate runs. That is another boundary result. The application’s Decision mapping applies to the branches it constructs. Documenting one error object for every imaginable HTTP failure would require configuring and testing the framework-generated paths too.

For this lab, the runner verifies the explicitly supported actor and ticket scenarios. Expanding the public API requires additional binding tests for the malformed bodies and media types the production contract intends to support.

## Understand lifetimes and cancellation in the request path

The policy evaluator is registered as a singleton because the lab implementation uses no mutable request state. It receives the caller as a method argument. Storing the current caller in a singleton evaluator field would let concurrent requests influence one another. A small demo can conceal that bug until two clients arrive together.

The caller accessor supplies the context used for this dispatch. Set it only after validating and constructing the current identity. A handler should use the context established by the trusted adapter rather than accepting a user ID from its own payload and treating that as authority. The same rule applies when another adapter later supplies a tool invocation.

Cancellation is also a boundary contract. The endpoint passes its token to dispatch, and the handler receives it. This calculation completes synchronously, so it has no long-running resource to interrupt. A future handler performing I/O should pass cancellation through to the appropriate operations and still account for uncertain completion. Cancelling an HTTP wait cannot guarantee that a remote provider did nothing.

That distinction becomes critical when approval is durable. Once the decision has committed, a closed browser does not erase it. Retrying the HTTP call needs the receipt and expected revision semantics described in Chapter 10. A cancellation token helps manage execution. The business cancellation command changes a case’s state. Treat those as different operations with different evidence.

## Trace a failing response to the right test

Suppose the manager's seven-day request starts returning a denial after a change. First run the same ticket as the employee and manager. If both fail, inspect where the web application constructs the caller identity and how the named reviewer policy evaluates it. Changing the duration calculation would not address this failure.

Different tests can answer different questions about the same request. Work from the reported symptom towards the smallest boundary that can reproduce it.

| Symptom | First check | What a passing check establishes |
| --- | --- | --- |
| Eight days is reported as eligible for the manager. | Evaluate the plain duration rule with seven and eight days. | The rule handles the limit correctly in isolation. |
| Employees get the same response as managers. | Send the same seven-day ticket with each caller through the web endpoint. | Identity setup, dispatch and the reviewer policy work together for the tested callers. |
| The manager request works in the debugger but returns a different body after publication. | Run the same HTTP cases against both published executables. | The builds agree on the observed response status and fields. |
| A future approval saves after the terms change. | Race the edit and approval through separate store connections. | The final write checks the reviewed revision under contention. |

Keep the failure check at the boundary that owns the behaviour. A rule test cannot detect a caller reconstructed incorrectly at the web endpoint. Conversely, a full web test may show a useful symptom while a small rule test makes the incorrect duration calculation easier to diagnose. [Microsoft's guide to testing ASP.NET Core applications](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/test-asp-net-core-mvc-apps)

## Evaluate a framework change through the contract

Suppose the team upgrades the Sinew package. Begin with the existing source and published contract cases. A successful compilation checks signatures and generated registration. Running the public route checks the result of composing the framework with this application.

Inspect changes to caller handling, failure codes and generated registrations before changing the expected outputs. If an upgrade changes policy-denied to another value, the team must decide whether to preserve the public reason through mapping or version the response. Silently updating a test to match new output can break a client that depends on the earlier contract.

The same care applies to a change in the model or parser. A new extractor may recognise more phrases, but it should not change which actor may invoke the query or how an eight-day duration is judged. The existing access and duration checks give the team a stable base for the language experiment.

No benchmark is required to establish those behaviour contracts. If runtime cost motivates an upgrade or a direct-call alternative, measure equivalent checks and payload work. An implementation that skips the reviewer policy may be faster while answering a different security question.

## Explain the feature to a new contributor

A new developer asks which part to edit to support another catalogue phrase. Begin at RequestPolicy and its fixture. If the request is to expose the query through another transport, begin at the entry adapter and identity translation. If the change allows another kind of caller, begin with the Access declaration, named policy and resource scope.

This walkthrough is the practical payoff of feature-oriented organisation. The contributor can locate the operation’s contract and follow its dependencies to the rule. The host remains the place to select adapters and configure the runtime. Public HTTP cases describe the behaviour the contributor must preserve.

Ask the contributor to reproduce one denial and one unfavourable business verdict before modifying code. They should be able to identify whether the handler ran and which check produced the response. That understanding is a stronger starting point than changing a registration until the form displays a green result.

## Compare access declaration with business policy

The access declaration answers whether this caller may enter the eligibility operation. The duration rule answers whether the requested terms fit the catalogue. These are successive decisions with different evidence. An agent acting for the manager is denied at entry in the current lab. A manager asking for eight days reaches the handler and receives an unfavourable advisory result.

Explain that distinction when reviewing response codes. A successful HTTP response can contain an ineligible verdict because the query itself completed correctly. A denied invocation must produce no handler effect. Neither case should be described as a failed database allocation because the feature performs none.

This distinction also guides extension. Adding a real approval operation requires its own authority, revision guard, durable receipt and follow-up obligation. Reusing the eligibility result as approval would give a calculation responsibility it never claimed. The small feature is complete within its stated boundary, and its limits make the next architectural step visible.

> **Inside Sinew**
>
> Inspect the manifest alongside the generated registrations. When a route moves from human-only to a wider caller set, the declaration shows the scope change. A direct request with the newly eligible caller establishes what the evaluator and handler actually do.

## Exercise and worked reasoning

Suppose an engineer proposes calling EligibilityHandler directly from a new endpoint to avoid dispatch overhead. Trace which responsibilities disappear. The rule still evaluates the ticket, but the caller-kind and named-policy checks in this feature would no longer run through the dispatcher.

A safe direct implementation would need an equivalent, reviewed access boundary. Benchmarking it would need to include that equivalent work. The attraction of the typed route is that its access declaration travels with the operation. The application still supplies identity, resource policy and HTTP mapping.

The next chapter changes the outcome from a calculated answer to a saved decision. That brings persistence, competing writers and uncertainty after commit into the design. We will retain the same discipline of tracing each guarantee through its normal entry path.

[Book contents](../CONTENTS.md) · [Previous chapter](08-designing-a-modular-monolith.md) · [Next chapter](10-modelling-business-rules-approvals-and-concurrency.md)
