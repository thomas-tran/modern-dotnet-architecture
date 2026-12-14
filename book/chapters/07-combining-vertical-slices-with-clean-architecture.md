# Chapter 7. Combining vertical slices with Clean Architecture

Clean Architecture organises dependencies so business policy can be expressed independently of delivery and infrastructure details. The domain contains the application’s business concepts and rules. The application’s use cases coordinate those rules. Outer adapters connect the use cases to mechanisms such as HTTP, a database or a resource provider.

The central rule concerns **source dependencies**. Code representing important policy should be understandable without importing the web framework or database driver. A vertical slice provides a way to locate one operation. Clean Architecture provides guidance about the dependencies inside and around that operation.

**Event-driven collaboration** lets independent owners react to published facts after they are established. An **invariant** is a condition the accepted business state must preserve. This chapter uses approval authority and the reviewed revision as examples.

## Locate the three ideas in one approval

Vertical slices group the code that carries out a particular intention. Clean Architecture directs source references towards stable application and business policies. Event-driven collaboration lets owners react to established facts across time. These describe different relationships, so they can coexist.

They conflict in practice when applied as competing templates. Requiring every slice to pass through a universal service and repository hierarchy can recreate the coordination cost the slice was meant to reduce. Letting every slice update any table can erase the ownership that makes an event contract trustworthy. Treat each rule as a response to a specific maintenance or correctness problem.

For approval, keep the typed input, coordination steps and result understandable as one operation. Share the invariant about who may approve. Hide database mechanics behind a boundary only where that boundary has a clear role and testable guarantee. Publish the accepted fact after the owner commits. This gives each architectural idea a concrete responsibility.

## Define policy, mechanism and boundary

**SQL**, Structured Query Language, expresses operations over relational database records. A **conditional update** changes only rows satisfying its stated conditions. A **unique constraint** prevents more than one row from using the same constrained key. **Transaction isolation** governs what concurrent transactions can observe and how their operations interact. These terms describe database guarantees that a persistence boundary must preserve. Chapter 10 develops them through a runnable experiment.


A **policy** expresses a decision the application must enforce. “A reviewer cannot approve their own request” is a policy. A **mechanism** carries out part of its implementation. Reading a row with Npgsql, the .NET driver for PostgreSQL, and returning HTTP 409 Conflict are mechanisms. We need both, and we want their relationship to be visible.

A **domain model** expresses business concepts such as a request revision and an approval. It can include state and behaviour. A small rule can also be a plain function over trusted facts. An **application use case** obtains those facts, invokes the rule and arranges the necessary effect.

An **adapter** translates between the application and an external mechanism. An HTTP adapter translates a request body and verified identity into an application operation. A persistence adapter translates a conditional approval attempt into database commands.

A **port** is a contract the application uses at one of those boundaries. In .NET it is commonly expressed as an interface. An approval-store port can promise an atomic attempt to accept a particular pending revision. The database adapter implements that promise.

## Explain dependency inversion

Suppose the use case directly constructs an Npgsql command. Its source code now depends on that driver. If the use case instead refers to an approval-store contract it owns, the adapter can depend on and implement that contract. This arrangement is called **dependency inversion**.

At runtime, the use case still calls an implementation that accesses the database. The source dependency points toward the application contract. The runtime call crosses into the adapter. This distinction explains why an architecture diagram can show an infrastructure arrow pointing inward while the application is executing a database operation.

**Dependency injection** supplies the concrete implementation when objects are constructed. The **composition root** is the part of the host that selects and registers those implementations. Dependency injection is a construction mechanism. The decision about which component owns the contract determines the architectural dependency.

This design makes a business rule easier to test with explicit facts. It also gives the persistence adapter a meaningful guarantee to verify against a real store. An interface only helps if its contract expresses the property the use case needs. [Clean Architecture and dependency direction](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)

## Combine the ideas within one operation

For ApproveRequest, keep the operation’s input, handler and result easy to find as a slice. Let its handler use a plain approval rule and a narrow persistence contract. The rule evaluates reviewer and request facts. The adapter preserves the required state at the final write. The HTTP adapter maps the result for the caller.

There is a practical cost. More boundaries mean more types, translation and contracts to understand. A simple permitted read may need only a scoped projection. A concurrent approval has a stronger invariant and deserves a more explicit boundary. The examples below make that choice for two operations within the same module.

## Start with the reviewer’s decision

Priya has two browser tabs open. In one she is the manager responsible for Maya’s request. In the other she is an engineer asking for a database of her own. Both tabs send an authenticated user with the reviewer role. Only one of those users’ actions should create an approval. On top of that, Maya has just shortened her request from seven days to three. Priya can be the right reviewer looking at the wrong terms.

A team could solve this in an HTTP filter, a Sinew pipeline behaviour, a database trigger or a handler. Each can reject a call. Choosing a location determines which facts the code can see, which changes can bypass it and how another developer can test the rule. This chapter follows a single decision all the way from Priya’s click to the write that makes it true.

You will draw two different diagrams of the same feature, run a plain C# decision table and walk a race between a reviewer and an editor. The C# exercise is self-contained. The persistent approval walkthrough shows where a database write must enforce the rule that the C# example evaluates.

## Two questions for one feature

For ServiceMind, group the approval contract, handler and response mapping around the use case. The handler loads the facts needed for that decision. A small function answers whether this reviewer can accept these terms. A persistence adapter applies a conditional transition. The host supplies authenticated identity and wires the pieces together. These responsibilities can start in one project. Splitting every class into a separate assembly on day one would increase build and navigation work without changing what happens when two users click.

```mermaid
flowchart TB
    Host[Host composition] --> Web[HTTP adapter]
    Host --> Db[PostgreSQL adapter]
    Web --> Use[ApproveRequest use case]
    Use --> Policy[Approval policy and facts]
    Use --> Port[Approval store contract]
    Db --> Port
    Db --> Driver[Npgsql]
```

*Figure 7.1. Arrows denote compile-time dependencies in the proposed design. The use case owns the store contract. The database adapter refers to that contract and supplies its implementation at runtime.*

Follow the bottom two arrows carefully. At runtime the handler calls into the adapter. In source code the handler refers only to an operation such as “try to commit this authorised revision”. The adapter must implement that operation with the concurrency semantics promised by its contract. If the port simply exposes a collection of records and a generic Save method, the use case has gained an interface while losing a way to express the property it actually needs.

A read feature can reasonably make a different choice. The review queue may execute a tenant-filtered projection in a query handler and return three display fields. Wrapping that query in the approval store contract would require the contract to change whenever the UI adds a column. Sharing the database does not require sharing that interface. Keep the projection scoped to an authorised view and give it a database integration test of its own.

## Decide which layer has the evidence

| Decision | Trusted evidence available | Owner |
| --- | --- | --- |
| Is the incoming user or agent authentic? | Verified session or service credentials | Entry adapter |
| May this kind of caller enter approval? | Caller kind and declared route policy | Sinew dispatch and application access evaluator |
| May Priya approve this request? | Tenant, requester, assignment, reviewer identity and business state | Requests use case and approval policy |
| Are these still the terms she reviewed? | Expected revision and current committed row | Requests persistence boundary |
| Did the decision create an obligation? | Decision record and staged work committed together | Requests transaction, expanded in Chapter 14 |

An access declaration on the operation gives every caller through Sinew the same first check. An agent acting for a manager remains an agent. The running lab already demonstrates this distinction. Its synthetic named policy checks a lab user ID. Extending that evaluator with every rule about catalogue revisions, request ownership and fulfilment would force unrelated dispatch paths to acquire database and domain dependencies. Give the entry policy enough information to decide entry. Give the use case the resource it must protect. [Existing caller adapter and access evaluator](../../src/ServiceMind.Eligibility/LabCaller.cs)

If a manager may approve only their assigned team’s requests, a single Boolean called “is manager” cannot express the rule. The server must derive the relationship between Priya and this particular request from trusted records. A browser can tell the server which revision it displayed. A browser assertion that Priya belongs to the right team cannot establish that relationship.

## Run the decision table in plain C#

Save the following complete teaching example as `ApprovalLesson.cs` in an empty directory outside another project. With .NET 10 run `dotnet run --file ApprovalLesson.cs`. The example begins after authentication. The two tenant values are independently obtained for the caller and the stored resource. The assignment flag represents the outcome of a trusted lookup. The integer revisions and short names keep the cases readable.

```csharp
var pending = new Review("Inventory", "Maya", 2, true);
var priya = new Reviewer("Inventory", "Priya", true, true);

var cases = new[]
{
    ("current terms", priya, pending, 2, Verdict.Allow),
    ("manager as requester", priya, pending with { Owner = "Priya" }, 2, Verdict.Hidden),
    ("different tenant", priya with { Tenant = "Finance" }, pending, 2, Verdict.Hidden),
    ("unassigned manager", priya with { Assigned = false }, pending, 2, Verdict.Hidden),
    ("agent acting for Priya", priya with { Human = false }, pending, 2, Verdict.Hidden),
    ("old browser tab", priya, pending, 1, Verdict.Refresh),
    ("decision already made", priya, pending with { Pending = false }, 2, Verdict.Refresh)
};

foreach (var (description, reviewer, request, seen, expected) in cases)
{
    var actual = Approval.Decide(reviewer, request, seen);
    Console.WriteLine($"{description} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(description);
}

record Review(string Tenant, string Owner, int Revision, bool Pending);
record Reviewer(string Tenant, string Id, bool Human, bool Assigned);
enum Verdict { Allow, Hidden, Refresh }

static class Approval
{
    public static Verdict Decide(Reviewer reviewer, Review request, int seen)
    {
        if (!reviewer.Human || reviewer.Tenant != request.Tenant ||
            reviewer.Id == request.Owner || !reviewer.Assigned)
            return Verdict.Hidden;

        if (!request.Pending || request.Revision != seen)
            return Verdict.Refresh;

        return Verdict.Allow;
    }
}
```

### Walk a decision through the function

1. **Read the control case.** Maya owns revision 2 in Inventory. Priya is a human reviewer assigned to that resource. The first case prints `current terms -> Allow`. That result means the proposed transition may be attempted with the facts supplied.
2. **Change the relationship.** The second case changes only the owner. Priya still holds her role and assignment. The conflict of interest comes from comparing two identities, so authenticating Priya again would give the same outcome.
3. **Change the tenant.** The third case produces `Hidden`. A deployed handler should already have scoped its lookup to the authenticated tenant. Checking this property in the rule makes an improperly assembled set of facts visible to a unit test. The function sees synthetic values in this exercise.
4. **Examine the order of checks.** Set the different-tenant case’s expected revision to 1 while keeping its expected verdict. It should still pass. Returning “refresh to revision 2” to a caller who cannot review this resource discloses its existence and current state.
5. **Move time forward.** The stale tab and the closed request return `Refresh`. Only after access succeeds can the use case explain this conflict. The external HTTP contract can give an authorised reviewer a 409 and an invitation to reopen the case.
6. **Find the boundary of the experiment.** Run it twice. Both runs allow the control case because no state is stored. This table tests decision logic. A test that expects only one of two real approvals to succeed must exercise the database.

A production route might reject an agent with HTTP 403 earlier, at dispatch. The plain rule uses a single hidden verdict for callers outside its review scope. A team may choose a more informative response for a signed-in requester looking at their own case. In that version, separate the right to read the case from the right to decide it and test both response bodies. The table deliberately withholds detailed conflict information until the caller has review access.

## Make the decision hold at commit

At 09:02 Priya obtains revision 1. At 09:03 Maya edits the duration to three days. Requests saves revision 2. Priya clicks Approve at 09:04. Even if both durations fall inside the seven-day catalogue limit, accepting revision 2 would record a decision about terms Priya never reviewed. The browser sends the expected revision as part of the command.

```mermaid
sequenceDiagram
    participant P as Priya
    participant H as Approval handler
    participant R as Approval policy
    participant D as Requests database
    participant M as Maya
    P->>H: Approve R42 as displayed at revision 1
    H->>D: Load authorised review facts
    D-->>H: Pending revision 1
    H->>R: Evaluate reviewer and terms
    R-->>H: Allow conditional attempt
    M->>D: Edit through Requests and commit revision 2
    H->>D: Change pending revision 1 to approved
    D-->>H: Zero rows changed
    H->>D: Roll back and recheck visibility
    H-->>P: Visible conflict, reopen current terms
```

*Figure 7.2. The edit lands after the handler has already evaluated a valid decision. The final database condition protects the revision across that gap. Maya’s arrow abbreviates the separate edit slice.*

Consider this proposed PostgreSQL statement. Parameter names use the application’s database command syntax. The example isolates the state transition. It assumes the earlier tenant-scoped lookup and reviewer checks and executes in the transaction that also records the decision.

```sql
UPDATE requests.cases
SET state = 'approved'
WHERE tenant_id = @tenant
  AND request_id = @request
  AND state = 'pending-review'
  AND review_revision = @expected
RETURNING review_revision;
```

The returned row is the evidence that this transaction won. Insert the immutable decision with that revision, the authenticated reviewer ID and the decision time. Commit both changes together. A failure to insert the decision must roll back the state change. A unique constraint on the tenant, request and approved revision adds a second line of protection against duplicate decisions in this first design.

Zero rows has several possible meanings. The case may be hidden, cancelled, approved or edited. A public response that always includes the latest revision would turn this update into an information leak. Re-evaluate visibility through the public read policy before reporting a conflict. If the resource is hidden, give the same response used for a missing resource. Correlate the internal decision reason with a request ID so operators can diagnose the issue without returning private facts to the caller.

### What if Priya’s assignment changes during approval?

Revision checks protect changes to the request. They do not automatically protect a related assignment row. Choose an explicit time at which eligibility to approve takes effect. For this reference design, Requests requires a valid local reviewer assignment through commit. One implementation can read and lock the assignment row within the approval transaction. Revocation must update or delete that same row and contend for the lock. Adopt one lock order across commands, keep the transaction short and test competing changes on separate connections.
Consider the two allowed histories. If revocation commits first, approval sees an inactive assignment and declines. If approval acquires the assignment lock first and commits, the audit trail shows a decision that preceded revocation. The application can still block subsequent fulfilment if its execution policy requires another current check. An organisation with an external directory cannot hold a local database lock on that directory. It must define the freshness it accepts for a local grant or use an authority that can make a stronger decision. A synchronous role lookup alone leaves a window before the database commit.

The same reasoning applies to Daniel’s external training evidence. The verifier can attest that the presentation satisfied the configured checks at a given time. Requests records which evidence supported the review. Fulfilment may again need current evidence before acting. Keep the raw credential, its signature verification and a model’s natural-language explanation outside the approval function. Give that function the trusted eligibility facts its use case requires. Later chapters add challenge binding and expiry to the contractor path.

## Test the chosen boundary from both directions

The inner policy tests vary facts while keeping infrastructure absent. The outer adapter tests vary real database outcomes while keeping the domain meaning fixed. Together they answer different failure questions. A rule can correctly return Allow while an adapter loses the expected revision. An adapter can atomically save a decision that the caller should never have been allowed to request.

For a module-level approval test, enter through the application operation, supply a verified test identity and seed only the records that operation may read. Assert the public result and the durable outcome. A negative test should require an unchanged decision count, not merely an HTTP denial. That catches an implementation that performs a write and only later decides to return an error.

A persistence test must use independent connections for competing changes. Calling two methods sequentially against the same fake store can exercise branches but cannot reveal database lock order, transaction isolation or unique-constraint behaviour. Chapter 10 supplies an executable relational model and specifies the additional PostgreSQL cases.

### Decide whether an abstraction has earned its place

Ask what would be lost if the approval store contract disappeared. Here, the contract names an atomic attempt to accept one current revision under a local grant. It helps the use case express a meaningful guarantee. An interface that merely mirrors every database-driver method would force the use case to understand the driver’s transaction model while adding another vocabulary to navigate.

Now ask the same question of the simple eligibility handler. Its only dependency is a pure calculation. Adding a catalogue repository solely to make that handler resemble approval would create a seam with no new responsibility. The design can remain small until policy storage or versioning creates a real requirement.

Clean Architecture principles guide which direction important dependencies point. They leave room to choose the number of projects and adapters appropriate to a particular operation. Review the concrete change a boundary protects, the test it enables and the cost of understanding it.

## Choose a persistence boundary that can be tested

Three plausible implementations fit this feature. An endpoint can issue the conditional SQL directly and return the result. For a small service with one entry point and few rules, this can be readable and economical. Its drawback here is that a second entry adapter must find a safe way to reuse the authority and decision logic without importing HTTP types.

A conventional repository can load a case and save changes through a unit of work. That can also work if it explicitly enforces concurrency, requires the expected revision and handles a failed save. A test double that always accepts Save will conceal the race in Figure 7.2. The important question for the repository designer is what a caller can observe when a write loses.

For ServiceMind use a feature-owned persistence operation with a narrow promise. Given an authenticated reviewer, case, expected revision and required local grant, attempt the transition and decision record atomically. Return either a committed decision identity or a typed failure the handler can map. The adapter owns transaction mechanics, and the application owns the meaning of “approved”. Automated tests should exercise the adapter against its actual database. The plain decision table stays fast enough to run on every edit.

| Test scope | Given and when | Observable result |
| --- | --- | --- |
| Plain policy | Human reviewer tries to approve their own request | No permission to attempt a transition |
| Dispatch | Agent acts for an authorised reviewer | Denial before the handler loads the case |
| Transaction | Two connections approve pending revision 2 | Exactly one committed decision for revision 2 |
| Rollback | Decision insert fails after state update | Case stays pending and decision count stays zero |
| Revocation | Revoker holds the local grant lock before approval | After revocation commits, approval is refused |
| HTTP contract | Unauthorised caller supplies an old revision | Hidden resource response reveals no current revision |

### Transfer the decision to procurement

A procurement application lets a manager approve a supplier quote. The price changes while the review page is open, and the manager belongs to two departments. Which parts of this design transfer? The quote owner supplies an immutable revision of the price and currency. The server derives the buyer’s department and the manager’s approval scope. The final write checks the expected revision. A PDF showing the old price can help the manager understand the conflict, but it cannot authorise paying the new price.

Which part requires fresh business analysis? A company might allow an earlier approval to stand after a price reduction. That changes the invariant. It might require a ceiling amount, a currency and rules about quantities and substitutions. Reusing ServiceMind’s simple equality comparison would encode a procurement policy nobody chose. The reusable architectural insight is the separation of displayed terms, authority and committed decision. The decision function itself belongs to its business domain.

Before closing the feature, ask Priya what the confirmation should say. “You approved Maya’s three-day request” is supported by the committed record. “Maya’s database is ready” needs a different owner to report a different fact. Chapter 10 follows the revision history. Chapter 14 follows the work the application now owes.

[Review the reference design](../REFERENCE-ARCHITECTURE.md) · [Run the companion exercises](../EDITION-NOTES.md)

[Book contents](../CONTENTS.md) · [Previous · 6. Understanding Vertical Slice Architecture](06-understanding-vertical-slice-architecture.md) · [Next chapter](08-designing-a-modular-monolith.md)
