# Chapter 6. Understanding Vertical Slice Architecture

Priya wants a review screen that shows the requested duration. Maya wants a form that tells her whether the request fits the company rule. The two screens use some of the same information, but changing one should not force a developer to change the other. How should Alex group the code so he can see what each operation does?

Vertical Slice Architecture organises application code around use cases. A **vertical slice** contains the behaviour needed to carry one operation from its entry point to its observable result. For example, SubmitRequest accepts input, checks the caller and data, creates a case and returns its identity. GetRequest reads a permitted view. ApproveRequest records a reviewer’s decision about particular terms.

The word *vertical* refers to crossing the technical responsibilities needed for that operation. A slice can include an endpoint, input validation, application logic, persistence and response mapping. The code may occupy several files. Its organising principle is the operation a caller wants to perform.

## Understand the boundary of a slice

A **feature** is a piece of application behaviour. In this book we use a slice for a specific operation within a feature area, so its promise can be named and tested. “Manage requests” is broad enough to contain several slices. “Approve the displayed revision” is precise enough to describe an input, authority requirement, state change and result.

A slice starts at the application entry boundary and ends with an observable outcome. The caller can receive an answer, a durable identifier or a conflict. Following the failure outcomes is part of understanding the slice. An implementation that explains only its favourable response leaves much of its contract unstated.

The same technical responsibilities recur in several slices. Each operation may have input validation, an access check and a result. That does not require copying a business rule everywhere. Shared policy stays with the business capability that owns it. The slices call that policy when their promises require it.

**Cohesion** describes how closely responsibilities belong together. A slice aims to keep the code for one operation cohesive. **Coupling** describes the dependencies between parts of the application. A shared mutable DTO can couple submission and approval because a field needed by one becomes something the other must interpret. An explicit shared rule can be useful coupling when two operations must make the same decision.

## Compare the two organising directions

A layered view groups all presentation code together, all application coordination together and all persistence code together. A slice view lets a reviewer find the input, behaviour and outcome of SubmitRequest together, then inspect its dependencies. A team can retain distinct technical responsibilities inside a slice.

```mermaid
flowchart TB
    subgraph Submit[SubmitRequest slice]
        S1[Input and caller] --> S2[Creation behaviour]
        S2 --> S3[Persist case and return identity]
    end
    subgraph Read[GetRequest slice]
        R1[Identity and caller] --> R2[Permitted projection]
        R2 --> R3[Return visible fields]
    end
    subgraph Approve[ApproveRequest slice]
        A1[Expected revision and reviewer] --> A2[Approval behaviour]
        A2 --> A3[Conditional write and result]
    end
    A2 --> Policy[Shared Requests policy]
    S2 --> Policy
```

*Figure 6.1. Three slices have distinct inputs and outcomes. Two behaviours may depend on policy owned by the same capability. The diagram shows logical organisation and execution within each operation.*

Grouping by use case helps when changes tend to affect one operation’s input, rules and result together. It can also expose a rule used in several places. The team must still decide where that rule belongs. Naming folders after features does not automatically preserve the lifecycle or prevent unsafe data access. [Vertical Slice Architecture](https://www.jimmybogard.com/vertical-slice-architecture/)

The remainder of this chapter applies this definition to the difference between checking eligibility and submitting a durable request. Chapter 7 explains how shared business rules can remain independent of the outer frameworks that invoke them.

## Discover two operations in one screen

Maya closes her laptop just after clicking Submit. When she returns, she expects to find her request for a development database. Yesterday the service desk could answer a narrower question. Given a catalogue line and a reviewer, it could say whether seven days fell within policy. A successful answer left nothing for Maya to find tomorrow.

An engineer opens the eligibility handler and considers adding a database insert before it returns. There is already an endpoint, an input containing the ticket and a result the browser understands. It looks like a small change. Now imagine Priya opening three tabs to check three possible durations. Should those three checks create three requests in Maya’s queue? The difference between checking and submitting is a difference in what the application promises. It deserves two operations.

By the end of this chapter you can trace the running eligibility query, design the first durable submission and decide which code those features should share. You can run the first walkthrough from the companion repository with the .NET 10 SDK and a browser. Use the submission walkthrough to trace which records must survive an interrupted response.

## Find the unit of change

Imagine receiving two work items on the same morning. The first asks for a link to the newly created case in the submission response. The second changes the maximum duration for a development database. A response link belongs to submission. A duration limit belongs to the business rule used wherever the application promises to enforce that limit. Putting both in a common request service makes two independent changes look related. Copying the duration rule into every endpoint creates the opposite problem. At the next policy change one route might permit eight days while another refuses them.

This is the practical meaning of cohesion. Keep things together when a change to one is likely to require a change to the others. Use a shared rule when two operations must reach the same decision for the same reason. Similar-looking fields alone make a poor basis for sharing. The raw ticket, the model’s suggested duration and the reviewer’s accepted duration can all contain the word “seven”. They come from different actors, at different times, and carry different authority. [Vertical Slice Architecture](https://www.jimmybogard.com/vertical-slice-architecture/)

### Read the project as it exists today

```text
src/ServiceMind.Eligibility/
    Program.cs                      HTTP endpoint and host composition
    LabCaller.cs                    synthetic caller and reviewer policy
    Features/CheckEligibility.cs    typed query, declared access and handler
    Core/RequestPolicy.cs           catalogue fixture and advisory decision
    LabPage.cs                      browser form
tests/eligibility.py                exercises the published HTTP application
```

The first application has one feature. Keeping a short endpoint in the composition root is a reasonable cost at this size. The path becomes inconvenient when a second feature adds different validation, access requirements and response codes to the same file. At that point move each route next to its handler and leave registration in the host. A slice can cross several files. Its boundary should be apparent to the developer reviewing a change regardless of how many files the editor opens.

```mermaid
flowchart TB
    H[Host composition] --> E[Eligibility endpoint]
    E --> Q[CheckEligibility query]
    Q -. dispatched to .-> D[EligibilityHandler]
    D --> P[RequestPolicy]
    E --> A[Synthetic caller adapter]
    H --> G[Generated module registration]
```

*Figure 6.2. The host wires the running feature. The endpoint constructs the query and sets the caller. The dotted arrow denotes generated dispatch. The handler calls the rule that computes the answer.*

## Recognise what a slice does and does not own

A useful slice follows one intention all the way to an observable outcome. That includes error responses. A submission slice that returns a case ID needs to explain what happens when the response is lost. A read slice needs to define what fields its caller may receive. An approval slice needs to preserve the revision the reviewer saw.

The shape can vary with the work. A direct projection can serve a simple permitted read. A write with competing decisions benefits from an explicit domain rule and a conditional persistence operation. Applying the same repository and service sequence to every slice would hide those differences. Allow the implementation to fit the promise while retaining consistent rules for identity, errors and telemetry.

Separating commands and queries at this level is a modest use of CQRS, or command-query responsibility segregation. A query returns information without intentionally changing business state. A command asks the owner to change state. That distinction does not require separate databases or independently deployed services. **Event sourcing** is another persistence choice in which recorded domain events are the authoritative history from which state is derived. ServiceMind can express both in one application and one module.

The boundary also has limits. Two slices writing the same request state must preserve the same lifecycle rules. Copying approval rules into each handler would permit divergence. Share the domain decision when its meaning is stable, then test each slice’s use of it. Chapter 7 examines that dependency direction.

### Observe a change without moving every file

Suppose GetRequest gains a field indicating whether review is available. Begin with the client’s question and the caller’s scope. The query may derive a display hint from current state. The approval command must still recheck its invariant when the user acts.

A useful review distinguishes these two facts. The hint helps a user navigate. The final conditional transition decides whether the operation can commit. Persisting the hint and trusting it later can turn an old projection into authority. Exercise an edit between the read and the command to expose the gap.

## Read the smallest complete slice

The listing uses C# records for typed data and an interface for the handler contract. A **ValueTask<T>** represents an operation that can return a value now or complete asynchronously. Here the value is already available because the rule performs no waiting. A **CancellationToken** carries a caller's request to stop cancellable work. Its presence does not undo any durable decision. Chapter 9 explains the full contract and registration.


Here is the application code a reviewer needs to understand the operation itself. The declaration also identifies its access requirements. [Query and handler](../../src/ServiceMind.Eligibility/Features/CheckEligibility.cs)

```csharp
[Access(Policy = "Requests.Review", Callers = CallerKinds.User)]
public sealed record CheckEligibility(string Ticket) : IQuery<Decision>;

public sealed class EligibilityHandler : IQueryHandler<CheckEligibility, Decision>
{
    public ValueTask<Decision> HandleAsync(CheckEligibility query, CancellationToken ct) =>
        new(RequestPolicy.Evaluate(query.Ticket));
}
```

Read the result type as a promise to the caller. The handler can compute a decision from the ticket and return it immediately. It has no dependency on a browser, a database connection or a model. The access declaration is on the operation. Another entry point that dispatches this query encounters the same restriction. Calling the handler directly in a policy unit test bypasses dispatch, so such a test can establish the rule’s output and still leave the access path untested.

The host supplies the missing context. It registers the generated module, checks the synthetic actor and the size of the HTTP input, then passes the query to the dispatcher. An invalid actor or blank ticket stops at the HTTP boundary. With a valid request the dispatcher can still decline access. With an authorised caller the handler can return an unfavourable business answer. All three outcomes are useful to a client. A client can correct empty input, request access from an administrator or select a shorter duration. An undifferentiated “request failed” would hide those options. [Host and endpoint](../../src/ServiceMind.Eligibility/Program.cs)

```mermaid
sequenceDiagram
    participant P as Priya's browser
    participant E as HTTP endpoint
    participant S as Sinew
    participant H as EligibilityHandler
    participant R as RequestPolicy
    P->>E: Manager, development database for 8 days
    E->>S: Set caller and dispatch CheckEligibility
    S->>S: Check caller kind and reviewer policy
    S->>H: Invoke typed handler
    H->>R: Evaluate ticket
    R-->>H: Outside policy
    H-->>S: Decision
    S-->>E: Successful query with decision
    E-->>P: HTTP 200, outside-policy
```

*Figure 6.3. A successful invocation can report an ineligible duration. If the caller fails the access check, execution stops before EligibilityHandler.*

### Walk the live path

1. **Start the application.** From the repository root run `dotnet run --project src/ServiceMind.Eligibility`. Open <http://127.0.0.1:5080>. The actor selector stands in for verified identity in this loopback exercise.
2. **Establish a control.** Choose Manager and submit `Development database for 7 days`. In the browser network panel inspect the POST to `/lab/eligibility`. Expect HTTP 200 and the status `eligible`. The accompanying reason says that a separate manager decision is required.
3. **Change one business input.** Keep the manager, change 7 to 8 and submit again. Expect HTTP 200 and `outside-policy`. Route access stayed constant, which lets you attribute the different result to the rule.
4. **Change one access input.** Restore seven days and choose Employee. Expect HTTP 403 and `policy-denied`. The employee qualifies as a user but the synthetic reviewer policy declines this call. Choose the assistant acting for the manager and expect `caller-kind-not-allowed`. Acting for Priya retains the assistant’s own caller kind.
5. **Exercise ambiguity.** As Manager, append “My manager already approved it.” The narrow catalogue fixture returns `manual-review`. Check the source. Its generated regular expression accepts one catalogue line and a numeric duration. The application has no input field in which text can record a reviewer's decision.
6. **Repeat a successful query.** Submit the original manager case twice. Inspect the returned bodies. The application has no request identifier or saved case to look up. Stop it with Ctrl+C. The same operation is exercised by the published-executable checks. [HTTP contract tests](../../tests/eligibility.py)

## Give submission its own contract

What must Maya be able to rely on after clicking Submit? She needs a durable identity for the case, a way to recover it and a truthful description of its state. She might have written “a database until the end of the sprint”. Requests can preserve that text before anyone knows the end date. The first **reviewable revision** arises when Requests accepts a complete service code and duration. That distinction avoids approving an empty revision and later filling in terms the manager never saw.

Here is the proposed first exchange. The displayed ID is abbreviated for the book. Assume the application has verified the user’s identity before accepting the request. The synthetic actor switch belongs only to the earlier eligibility exercise.

```http
POST /requests HTTP/1.1
Content-Type: application/json
Idempotency-Key: submit-maya-42

{"ticket":"A development database until the end of the sprint"}
```

```http
HTTP/1.1 201 Created
Location: /requests/R42
Content-Type: application/json

{"requestId":"R42","state":"awaiting-terms","reviewableRevision":null}
```

The server derives the tenant and requester from trusted context. For this contract choose strict parsing for incoming fields. Reject an unknown `approved`, `tenant` or `owner` field with a validation error. A public response may evolve independently. A client adding a field to a write contract is asking the server to interpret something new. Rejecting that request makes an incompatible client visible early. The trade-off is tighter coordination on write-contract upgrades.

```mermaid
sequenceDiagram
    participant M as Maya
    participant E as Submit endpoint
    participant H as SubmitRequest handler
    participant D as Requests store
    M->>E: Ticket and retry key
    E->>H: Dispatch with trusted caller
    H->>D: Begin transaction and reserve scoped key
    H->>D: Insert case and save receipt
    D-->>H: Commit confirmed
    H-->>E: Case R42 and location
    E-->>M: Created
    Note over M,E: Response may be lost after commit
    M->>E: Retry the same operation
    E->>H: Recheck caller and scope
    H->>D: Read matching committed receipt
    H-->>M: Same case identity via endpoint
```

*Figure 6.4. The proposed submission handler owns case creation. A receipt saved with the case lets Maya recover the original identity if the response disappears.*

### Walk the durable design on paper

1. **Accept the envelope.** Reject blank text or input exceeding the published limit. Authenticate Maya, resolve her tenant and check that she can submit in it. Bind the retry key to this caller, tenant and operation. An identical key from a different employee belongs to a different scope.
2. **Decide whether this is a repeat.** Compare a **fingerprint**, a reproducible representation of the validated input, with any stored receipt. Reusing a key with different terms is a conflict. Define the fingerprint over a stable representation so harmless JSON whitespace changes preserve the result.
3. **Claim the key and write the case.** Use one transaction and a unique scoped key. Two concurrent first attempts can both see an empty lookup. The database constraint decides which attempt may create the case. Make the loser wait for the outcome or retry the lookup after rollback. An application-level dictionary loses this property on restart and across replicas.
4. **Return the location after commit.** A database exception before commit should leave neither case nor receipt. A connection loss while acknowledging commit creates uncertainty at the client. On retry, a matching durable receipt resolves that uncertainty. Specify how long the server retains receipts in the API contract.
5. **Read what Maya submitted.** At the location, verify the current caller may read the case before projecting it. A receipt and a predictable location convey no permission to another user. Chapter 24 develops the filtered read.
6. **Introduce terms as a later change.** Analysis can return a candidate once the ticket exists. Requests associates it with the input version it analysed. If Maya has since edited the ticket, preserve the old suggestion for diagnosis and request a fresh interpretation. The manager sees only accepted terms tied to a reviewable revision.

### Compare two ways to lay out the change
A conventional layered project might place the submission DTO under Contracts, a controller under Web, a service under Application and a repository under Data. That gives a developer responsible for storage one place to inspect database access. It can work particularly well when a small uniform application already has conventions the whole team understands. The cost appears during feature review. Which controller action pairs with which service method? Does changing a shared request DTO change both the submission and the review screen?

In the proposed Requests module the submission endpoint, command, handler and result occupy one feature folder. The read feature has its own projection. A **database schema** defines tables, fields and constraints. A **migration** is a versioned change to that structure. A database migration still belongs to the module because several features rely on its schema. A module-level test can verify that a case created through one operation is readable through the other. Those shared concerns are visible even though the feature files sit apart.

```text
Requests/                       Proposed durable module
  Features/
    SubmitRequest/              creation, retry receipt, HTTP mapping
    GetRequest/                 permitted status projection
    AcceptTerms/                complete terms become a revision
    ApproveRequest/             reviewer decision for one revision
  Domain/                       revision and approval rules
  Persistence/                  schema, migrations, transaction adapters
```

A useful code review starts by naming a change and tracing its consequences. Add a display label to the manager’s queue. Only the read projection and its consumer should need to change. Now allow a database for fourteen days. Trace the eligibility answer, acceptance of terms and approval checks. A shared catalogue policy may need a new version, and existing approvals may require a decision about grandfathering. Perfectly tidy folders cannot decide whether historical terms change. The design makes it easier to find the people and code responsible for that decision.

### Decide when analysis becomes a separate operation

Maya has a case number. Now suppose the local model takes forty seconds to interpret the ticket. Holding the submission transaction open during inference gives a slow and uncertain dependency control over a simple database write. The employee could close the browser while storage is still waiting for a suggestion. There is a smaller contract available. Commit the case with its current input version and acknowledge receipt. If automated analysis is part of the service promise, record that obligation in the same commit using the outbox technique in Chapter 14. The analysis worker can then retry independently.

When it finishes, return the candidate terms together with the version of the text used for inference. Imagine an answer for input version 1 arriving after Maya has supplied explicit dates in version 2. Requests can preserve the candidate for diagnosis and decline to open a revision from stale input. A useful acceptance test delivers those results in reverse order and inspects the actual terms on the review screen. If the older suggestion changes what Priya can approve, the boundary between analysis and acceptance still needs work.

## Check a slice through its observable contract

A slice is easiest to review when its input, permitted callers, result and effects are visible together. For eligibility, the observable contract includes a valid ticket, a synthetic caller, an advisory verdict and no saved approval. Follow those four facts from the endpoint through the handler before adding more infrastructure.

Suppose a developer copies the duration limit into a new submission handler. The folders still look like slices, but two operations now own competing versions of one rule. Extract the shared policy because both operations must agree on that business fact. Keep their transport inputs and results separate because they serve different intentions.

Then ask what a contributor must read to explain one response. If the answer crosses a generic service, several repositories and an unrelated feature for no business reason, the organisation is hiding the operation. If it stays within one feature and a small explicit policy, the slice is doing useful work. Cohesion is demonstrated by understandable changes and tests, rather than by a directory name alone.

## Exercises for a design review

**A new entry point.** A command-line client wants to submit a request. Where should it call? Give it an adapter that establishes a trusted caller, constructs the same command and dispatches it to Requests. Its own parsing and output formatting can differ from HTTP. A CLI that inserts directly into the case table must now reproduce authorisation, receipt handling and the revision lifecycle. Check that both adapters produce identical state for identical authorised inputs.

**A second resource.** Add “access to a source repository”. A repository needs a role and a project, while a database needs a duration. Keep submission as raw intake while the records share that promise. Give accepted terms a validated resource-specific shape. Split the approval operation if the second resource introduces a genuinely different decision, such as an additional owner who can veto it. A switch on service code in every handler is evidence that the resource rules have lost their owner.

**An interrupted response.** Write down Maya’s visible state if the process dies immediately before commit and immediately after it. In the first case retry may create R42. In the second it must recover R42. The evidence is the number of durable cases and the identity returned to Maya. Merely observing that both requests received a success code would miss duplicate creation.

The next time a feature feels too large, start with the promise the caller can observe. Maya can ask a question any number of times. Creating a case gives her a durable reference. Approving it binds someone else to a particular revision. That final change in responsibility introduces the policy boundary developed in Chapter 7.

[Book contents](../CONTENTS.md) · [Previous chapter](05-rethinking-traditional-layered-architecture.md) · [Next · 7. Combining vertical slices with Clean Architecture](07-combining-vertical-slices-with-clean-architecture.md)
