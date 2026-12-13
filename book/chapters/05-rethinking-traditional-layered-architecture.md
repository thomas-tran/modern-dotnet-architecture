# Chapter 5. Rethinking traditional layered architecture

Layered architecture organises software by technical responsibility. Code concerned with HTTP belongs to a presentation layer. Code that coordinates an operation belongs to an application layer. Business rules belong to a domain layer, and database access belongs to a persistence layer. A layer gives related code a home and defines how that code may depend on other parts of the application.

We will examine this structure before deciding what to change about it. First we need a vocabulary for following a request through the layers.

## Understand the responsibilities

A **use case** is an operation that achieves a caller’s goal. Checking whether seven days is permitted is one use case. Recording a manager’s approval is another. A use case describes behaviour, while a layer groups a particular kind of responsibility used to implement that behaviour.

An **HTTP endpoint** receives a request at an address, translates its input and returns a response. In an MVC application a **controller** groups endpoint actions. A controller can establish the request’s identity and translate a result into an HTTP status without containing the business rule itself.

An **application service** coordinates a use case. It can obtain the facts needed for approval, ask a rule for a decision and arrange the write. A **domain rule** expresses a condition the business requires, such as the maximum duration or the prohibition on approving one’s own request.

A **repository** provides operations for reading or changing stored data. The name does not determine how broad its interface should be. A repository can expose a carefully defined conditional update or a general-purpose Save method. Its actual guarantee matters when we later consider competing changes.

A **data transfer object**, often abbreviated to DTO, carries information across a boundary. It might represent fields accepted by an endpoint or columns returned to a page. A DTO’s fields describe the contract at that boundary. The fact that two operations contain DurationDays does not mean their callers should have equal permission to change it.

Follow a simple example. A controller accepts a request to approve a case. An application service loads the case, asks the domain rule whether the reviewer may act and uses persistence to record a decision. That sequence crosses several layers while implementing one use case.

## Understand dependencies before drawing arrows

A **source dependency** exists when one piece of code references another type or API. If a domain rule accepts an ASP.NET Core request object, the rule depends on an HTTP representation. Changing that representation can affect the rule even if the business policy stays the same.

**Runtime collaboration** describes which object calls which during execution. An application service may call a repository implementation through an interface. In source, it refers to the interface. At runtime, the host supplies a concrete object. Later diagrams identify which kind of dependency their arrows represent.

Layers are logical boundaries. The application can compile into several assemblies and still deploy as one unit. An assembly is a compiled .NET library or executable. A separate process introduces communication and failure boundaries in addition to code organisation. [Application layers and deployment](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)

With these definitions, we can investigate a concrete maintenance problem. We will compare a display change with a business-policy change and ask whether the existing boundaries make each operation understandable.

## Begin with the review queue

Priya asks for a small change to the service desk. When she opens her review queue, she wants to see the proposed duration without opening every case. Alex finds the queue controller, follows its service call and discovers that the returned object is also used to submit requests and save approvals.

Adding a property looks harmless. The shared object now has a field that a submitting employee can send, a reviewing manager can read and a repository can write. Which of those callers should control it? Alex must answer that question before making the requested display change.

This chapter examines the familiar layered application on its own terms. We will trace two changes through a plausible implementation, identify where layering helps, and determine when another organisation would make those changes easier to review. The examples are proposed designs for the durable application. The running eligibility project supplies the concrete rule we will use in the comparison.

## What a layer promises

A simple ServiceMind implementation might use the following organisation.

```text
ServiceMind.Web/
    Controllers/RequestsController.cs
    Models/RequestModel.cs
ServiceMind.Application/
    Services/RequestService.cs
ServiceMind.Domain/
    Request.cs
    CataloguePolicy.cs
ServiceMind.Infrastructure/
    RequestRepository.cs
```

A developer responsible for database access knows where to look. A reviewer can inspect the web project for HTTP-specific behaviour. The source projects can also impose restrictions on references. A domain project that references only the base class library has a clear boundary against web and database dependencies.

Layering describes logical organisation. These projects can compile into one application and deploy together. Putting Infrastructure on a separate server would add a network boundary with quite different failure characteristics. Microsoft’s architecture guide makes this distinction between logical layers and physical tiers explicit. [Common web application architectures](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)

```mermaid
flowchart TB
    W[Web controller and HTTP models] --> A[Application use cases]
    A --> D[Domain rules]
    A --> P[Persistence contract]
    I[Infrastructure implementation] --> P
    I --> DB[(Database)]
```

*Figure 5.1. This layered design uses an application-owned persistence contract. Arrows show source dependencies except for the Infrastructure-to-database connection. The application can use the contract without referencing the database driver.*

Layered architecture does not require business logic to depend directly on a database library. Dependency inversion can place a contract in the application and its implementation in Infrastructure. That is a useful option within a layered design. We should evaluate the boundaries the code actually enforces before attributing a problem to its folder names.

## Trace one approval through the layers

Assume a manager opens a pending case and approves it. A thin controller reads the request ID and expected revision, then passes the verified caller and input to an application operation. That operation loads review facts, evaluates policy and asks persistence to attempt a conditional transition.

```mermaid
sequenceDiagram
    participant P as Priya
    participant C as Requests controller
    participant S as Request service
    participant R as Approval rule
    participant D as Request repository
    P->>C: Approve case and expected revision
    C->>S: Approve with verified caller
    S->>D: Load permitted review facts
    D-->>S: Requester, terms and revision
    S->>R: Evaluate reviewer and terms
    R-->>S: Permit conditional attempt
    S->>D: Commit only the expected pending revision
    D-->>S: Committed or conflict
    S-->>C: Application result
    C-->>P: HTTP confirmation or conflict
```

*Figure 5.2. The use case coordinates an approval while the domain rule evaluates facts. The repository must preserve the expected revision at the final write. A layered call sequence can express the complete operation correctly.*

There is a useful distinction between the interfaces in this sequence and the guarantee the business needs. A repository method named Save may hide the expected revision in a change tracker or omit it entirely. The code reviewer needs to inspect its actual semantics. **Atomicity** means related changes are accepted together or none are accepted. **Optimistic concurrency** accepts a write only when the expected version or condition still holds. An interface alone establishes neither guarantee.

Equally, a RequestService can contain a small set of cohesive operations or grow into a coordinator for every part of onboarding. Its name tells us little about that distinction. Follow the responsibilities, data and tests.

## The first change is a new display field

Return to Priya’s queue. The proposed duration already exists in accepted terms. The application needs to project that value alongside the requester and case status. It does not need to let the client choose the persisted duration through a generic update endpoint.

A narrowly defined read model can express the intended result.

```csharp
public sealed record ReviewQueueItem(
    Guid RequestId,
    string RequesterDisplayName,
    int DurationDays,
    int ReviewRevision);
```

This is an illustrative DTO declaration. It contains values the review page needs, including the revision that identifies the terms. The requester display name is useful for presentation. It should not become the identity used to prevent self-approval. The application retains stable user identities for that decision.

Now compare a shared mutable model.

```csharp
public sealed class RequestModel
{
    public Guid Id { get; set; }
    public string? Ticket { get; set; }
    public int DurationDays { get; set; }
    public string? Status { get; set; }
    public string? ApprovedBy { get; set; }
}
```

If submission, review and update all bind this shape, the developer must establish what each caller can set. An employee can send a value for ApprovedBy even when it should be derived from authenticated context. The server can reject or ignore the field, but those rules become part of every endpoint sharing the model.

The problem arises from combining different contracts. A submission accepts ticket text. A queue displays selected fields. Approval accepts an expected revision and obtains the reviewer from trusted context. Separate contracts make those differences visible at the boundary. A layered application can adopt those contracts without changing its deployment.

### Walk through the display change

1. **Find the source value.** Identify the accepted revision that supplies the duration. Avoid substituting a new model suggestion that has yet to become accepted terms.
2. **Define the read contract.** Add DurationDays to the queue projection. State whether a case awaiting clarification appears and how missing terms are represented.
3. **Scope the query.** Derive the tenant and reviewer scope from trusted context before returning any rows.
4. **Update the consuming page.** Display the value with its unit. Keep the displayed revision available for the later approval command.
5. **Check the other operations.** Submission and approval contracts should have no new writable field solely because the queue gained a column.
6. **Verify the result.** Read a case with accepted three-day terms and an older seven-day suggestion. The queue must show three days.

This small walkthrough reveals the shape of the change. If updating the queue requires editing an agent prompt or a provider adapter, the read path depends on concerns outside its responsibility.

## The second change is a policy amendment

The catalogue owner now changes the maximum duration from seven days to five. This is a different kind of work. Eligibility, acceptance of proposed terms and approval may all need to consult the revised rule.

A review-queue DTO is an appropriate place for a display column. It is a poor place for the authoritative limit. Putting the limit in a UI validator improves feedback but leaves other entry points free to disagree. Putting it only in a provider adapter means the manager can approve terms the application will always refuse to fulfil.

The rule needs an owner in the Requests capability. Each operation calls that rule when its promise requires it. For the current eligibility lab the authoritative calculation lives in RequestPolicy. Later, the durable implementation will make policy version and historical decisions explicit. [Existing catalogue policy](../../src/ServiceMind.Eligibility/Core/RequestPolicy.cs)

| Concern | Effect of the five-day policy |
| --- | --- |
| New eligibility check | Six days receives an unfavourable business verdict. |
| Newly accepted terms | Requests refuses six-day terms under the new rule. |
| Review queue | Displays the accepted duration and any applicable eligibility state. |
| Historical approval | Preserves the duration and policy context reviewed at the time. |
| Pending fulfilment | Applies the execution policy chosen for already approved work. |

The final two rows require a business decision. Should approvals made yesterday remain valid? The team could honour them, block execution or ask for renewed review. Editing a constant cannot settle that question. The implementation must record and test the chosen treatment of existing cases.

### Walk through the policy change

Begin by writing examples for a new four-day request, a new six-day request and an already approved six-day request. Decide the expected result for each before editing code. Locate every independent calculation of the duration limit. Consolidate only calculations that enforce the same rule at the same policy version.

Then update the authoritative rule and run its tests. Exercise the actual operations too. A correct pure function does not prove that an endpoint calls it or that a command preserves the expected revision. Inspect the approved case after the change and confirm its historical terms still explain the original decision.

This is where the cost of a shared service can become visible. If several service methods each contain a slightly different limit, the developer must determine whether the variation is intentional or accidental. A separate method for every caller can duplicate policy. One giant generic method can conceal policy. The rule’s name, inputs and tests should make its meaning clear.

## Recognise the useful and harmful forms of sharing

Sharing is useful when it captures a concept that must change consistently. The seven-day limit, a request identity and a conditional approval transition are candidates. Sharing is harmful when it connects operations merely because their shapes look similar.

A proposed duration, an approved duration and a provider’s allocation duration may all be integers. Their histories and authority differ. One shared mutable DurationDays property lets a later interpretation overwrite accepted terms unless every writer follows the same informal convention. Separate records preserve the distinctions when a user edits a ticket or a provider reports an unexpected result.

The same reasoning applies to generic repositories. A generic insert or read operation can remove repetitive plumbing. Approval still needs a contract that explains what happens when the pending revision changes. A repository exposing every table operation may make it easy for Analysis to alter a Requests decision directly. A narrower operation can make the forbidden write difficult to express.

Evaluate shared code through a concrete change. Ask what another feature must understand to use it safely, and what other callers must change when it evolves. Those questions provide better evidence than counting how many lines an abstraction removes.

## Decide whether to refactor

A small layered application with clear use cases and stable contracts can remain straightforward to maintain. Moving its files has a cost. Developers need to learn the new layout, adjust references and retain behavioural coverage while the structure changes.

For ServiceMind, the next capabilities include several independent operations with different inputs, access policies and failure paths. We want a reviewer to follow one of those operations from entry to outcome. Vertical slices provide that navigation, while shared business rules remain visible within their owner.

A sensible migration starts with one operation. Move its request, result and handler together. Preserve the endpoint contract. Run the same access and business cases before and after the move. Leave a genuinely shared policy in its current owner until there is a reason to change it. A large rename that simultaneously changes policy, persistence and responses makes regressions harder to attribute.

Record the reason for the migration in terms of the observed dependency problem. “The queue and approval share a mutable HTTP model” is actionable. “Layers are bad” gives the next developer little guidance.

## Examine the tests before moving the feature

A structural refactor is easier to assess when the team has a record of observable behaviour. Start at the public contract. For the running eligibility feature, an employee receives a denial, a manager receives a duration verdict and unfamiliar wording goes to manual review. Those behaviours remain meaningful if the files move.

Inside a proposed durable layered application, identify what each test actually establishes. A controller test with a mocked service can verify response mapping. It cannot establish that the service applies the revision guard. A service test with a repository that always saves can verify a branch but cannot establish that two competing database writers produce one decision.

Use those limits to plan coverage around a refactor. Preserve HTTP tests for status and response bodies. Preserve pure policy cases for catalogue and reviewer rules. Run persistence integration tests for the conditional write and transaction. The tests can follow stable promises even while classes and folders change.

Suppose a controller currently tests that RequestService.Approve was called once. After moving approval into a typed handler, that assertion fails because the collaboration changed. Ask what user-visible property the test was intended to protect. If the purpose was to prevent repeated durable decisions, assert the persisted decision count through the feature’s normal entry path. That assertion will survive a legitimate change in the internal call graph.

This does not eliminate the value of focused unit tests. A controller with several error mappings deserves small tests for each result. The distinction is whether the test states a behaviour the application promises or merely restates the implementation’s current arrangement of methods.

### Review a proposed generic service

An engineer proposes a shared ExecuteRequest method accepting a mutable request object and an action string. It can submit, approve or cancel depending on the action. This reduces the number of public methods but combines three contracts.

Walk through approval. Which input fields are valid? Which caller supplies the reviewer? Which status values are allowed? Does cancellation need the same expected revision? Can submission include a decision time? An implementation can answer these questions with branches, but every caller must now understand which subset of one shape applies.

A typed ApproveRequest operation can require an identity and expected revision while excluding writable requester and status fields. A CancelRequest operation can express its own state policy. Submission can accept bounded ticket text and derive ownership. These types do not by themselves secure the endpoint. They reduce the number of invalid combinations the operation has to interpret.

The same review applies to result types. A single mutable response carrying optional case, decision, provider and error fields allows many combinations that no feature intends to return. Small result contracts make the feature’s outcomes easier to inspect and document.

## Use dependency direction to isolate a business test

Consider a layered implementation whose domain rule imports an HTTP request type because that type already contains DurationDays. The dependency now points from policy toward a transport-specific representation. Testing the duration rule requires knowledge of the endpoint contract, and changing HTTP binding can affect the policy signature.

Give the rule the facts it needs, such as a validated service code and duration. The endpoint or application operation performs the translation. The domain test can then vary durations independently of route parsing, JSON defaults or authentication setup.

There is a cost to that translation. Developers maintain more than one representation, and a mapping bug can send the wrong value into an otherwise correct rule. Test the boundary too. Submit a request with the duration the reviewer actually saw and inspect the recorded terms. Isolating policy makes it easier to test, while a boundary test verifies its correct use.

This explains why neither “one model everywhere” nor “a new model for every class” is a sufficient architectural rule. Choose a representation for a meaningful boundary. Preserve identity and meaning across the mapping. Share a type when the callers agree on its semantics and authority. Matching property names alone can conceal different contracts.

### A refactoring acceptance note

Before changing the example layout, write a short note a reviewer can use.

| Concern | Before the change | Required after the change |
| --- | --- | --- |
| Public submission input | Bounded ticket text and trusted caller | Same accepted values and ownership |
| Review display | Current accepted revision | Same source of terms, with the new duration column |
| Approval | Authorised reviewer and expected revision | Same invariant and conflict response |
| Persistence | One decision for one winning transition | Same transaction and uniqueness properties |
| Troubleshooting | A case can be traced to its decision | Stable case and decision identities |

With that note, the pull request can explain a structural improvement in terms of behaviour the team is preserving. A successful migration makes the next change easier to locate while keeping those outcomes intact.

## Walk a change from its requirement to its tests

Priya asks for the requester’s team on the review page. Begin by identifying the read operation that produces the page. Add the field to that projection and verify its permitted data source. The approval input can continue carrying the case and expected revision. It does not need a team string supplied by the browser.

Now change the rule so a reviewer must hold a current team assignment. That affects the authoritative decision path. A display field is insufficient because it may be stale or modified by the client. Add the trusted assignment to the policy facts and preserve the required validity through commit. Test an allowed assignment, a different team and removal before acceptance.

Both changes mention a team, but they have different owners and evidence requirements. This is why tracing a use case matters more than counting layers. A layered design can express those boundaries well. The warning sign is a shared object or service that forces unrelated read and write changes to travel together.

## Exercise and worked reasoning

A new catalogue entry offers repository access. It needs a project and role, while the database needs a duration. The team proposes adding Project, Role and DurationDays to the common RequestModel and using it everywhere.

Sketch the submission, review and approval contracts. Submission can initially retain text. Accepted terms need a validated resource-specific shape. The queue can return a summary appropriate for each resource. Approval identifies the accepted revision and derives the reviewer identity. Reusing the generic model would oblige each caller to interpret which fields are meaningful.

Then identify one shared rule. Self-approval remains forbidden for both resources, so the reviewer/requester comparison can belong to the Requests policy. A rule deciding permitted repository roles belongs to the resource policy. This exercise leads directly to Chapter 6, where the feature becomes the unit of organisation.

[Book contents](../CONTENTS.md) · [Previous chapter](04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) · [Next chapter](06-understanding-vertical-slice-architecture.md)
