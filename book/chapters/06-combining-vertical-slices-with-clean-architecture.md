# Chapter 6. Combining vertical slices with Clean Architecture

Priya has two cases open. Maya is the requester in one. Priya herself is the requester in the other. Both calls can carry a valid reviewer role, but the application must refuse self-approval.

Now Maya shortens her request while Priya still has the earlier page open. Authenticating Priya again will not make the displayed terms current. The approval slice needs resource facts and a storage guarantee as well as an entry check.

Clean Architecture, introduced in Chapter 3, guides source dependencies towards business policy. A vertical slice helps us find one operation. Dependency rules help us keep that operation's policy understandable independently of HTTP, a database driver or a provider.

## Distinguish policy from its mechanisms

Here, policy means the rules used for one decision, in the sense of Chapter 1. The self-approval rule is policy: it compares requester and reviewer identities. A **mechanism** carries out part of the implementation, such as reading a row or returning HTTP 409 Conflict.

An **invariant** is a condition accepted business state must preserve. For this feature, an approval must belong to an authorised human and the current complete terms they reviewed.

A **domain model** gives those concepts a precise representation. It can include state and behaviour, or a small rule expressed as a plain function over trusted facts. The application operation obtains those facts and arranges the effect.

An adapter, introduced in Chapter 3, connects the operation to an outer mechanism. A **port** is the application contract used at that boundary. In .NET, an interface commonly expresses the port.

These are useful divisions when they protect a real promise. A pure duration calculation does not need a repository solely to resemble a more complicated approval operation.

The PostgreSQL adapter in Figure 6.1 uses **Npgsql**, the .NET database driver that sends commands to PostgreSQL. It is an outer implementation detail, not an approval rule.

## Own the contract that the operation needs

Suppose the approval handler directly constructs database-driver commands. Its source now depends on that driver. With **dependency inversion**, the application instead owns a contract such as “attempt approval of this current pending revision”. The database adapter implements it.

```mermaid
flowchart TB
    accTitle: Figure 6.1
    accDescr: The host composes the HTTP adapter and PostgreSQL adapter. HTTP calls ApproveRequest, which references its policy and storage contract. The PostgreSQL adapter references that application contract and the Npgsql driver.
    Host[Host composition] --> Web[HTTP adapter]
    Host --> Db[PostgreSQL adapter]
    Web --> Use[ApproveRequest use case]
    Use --> Policy[Approval policy and facts]
    Use --> Port[Approval store contract]
    Db --> Port
    Db --> Driver[Npgsql]
```

*Figure 6.1. Arrows denote source dependencies. The approval use case owns its storage contract. The database adapter depends on and implements that contract.*

At runtime, the use case still calls into the adapter. The inward source arrow does not reverse execution. The distinction is between referring to an application promise and referring to a particular implementation.

**Dependency injection** supplies the concrete implementation when objects are constructed. The **composition root** selects and registers those implementations in the host. Injection is a construction mechanism; contract ownership determines the architectural dependency. [Dependency direction in .NET applications](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)

Choose a meaningful contract. A generic Load and Save pair can hide whether a changed revision causes conflict. The approval port should expose a committed decision or a classified refusal, with no partial decision if the attempt fails.

A permitted read can make a simpler choice. A tenant-filtered queue projection, a read view built from the saved cases, need not acquire the same port as approval. Adding a display column should not change the contract protecting the write.

## Put each check where its evidence exists

| Question | Evidence available | Responsibility |
| --- | --- | --- |
| Who is calling? | Verified session or workload credentials | Entry adapter |
| May this caller kind enter approval? | Established caller context and declared policy | Dispatch access boundary |
| May Priya decide this case? | Tenant, requester, assignment and current state | Requests use case and policy |
| Are these still the reviewed terms? | Expected revision and current stored state | Conditional persistence operation |
| What work follows the decision? | Accepted decision and retained obligations | Owning transaction |

The lab's policy evaluators check only a user ID or a role claim. Before approving Maya’s database request, ServiceMind must check that Priya is assigned to review that case. A global Boolean called isManager cannot express that relationship.

The same distinction applies to an agent acting for Priya. It remains a software actor. An entry adapter that silently converts it into Priya's human identity can defeat a user-only declaration before the resource rule runs.

The local policy below begins after identity and resource facts have been established. It does not implement authentication.

## Run the approval policy without infrastructure

The complete listing below is a standalone program. The "Run, expect, break" section at the end of the chapter runs it.

Predict two verdicts before running the listing. Priya is assigned to Maya’s case but has yesterday’s revision open. Another manager knows today’s revision number but has no assignment. Priya can be told to reopen the terms (Refresh). Telling the second manager to refresh would reveal that the case exists (Hidden). A caller who can already see the case but may not decide it gets Forbidden. That covers Priya on her own request, or an agent acting for her. Hiding a case its own requester can read would only confuse her. The last verdict, Allow, lets an authorised reviewer attempt the guarded write. The HTTP adapter translates these application results for its caller: Hidden becomes 404, Forbidden 403 and Refresh 409.

The caller and case tenant values come from separate trusted sources. Assignment represents a trusted relationship lookup. Short names and integer revisions keep the decision table readable.

```csharp
var pending = new Review("Inventory", "Maya", 2, true);
var priya = new Reviewer("Inventory", "Priya", true, true);

var cases = new[]
{
    ("current terms", priya, pending, 2, Verdict.Allow),
    ("manager as requester", priya, pending with { Owner = "Priya" }, 2, Verdict.Forbidden),
    ("different tenant", priya with { Tenant = "Finance" }, pending, 2, Verdict.Hidden),
    ("different tenant, old tab", priya with { Tenant = "Finance" }, pending, 1, Verdict.Hidden),
    ("unassigned manager", priya with { Assigned = false }, pending, 2, Verdict.Hidden),
    ("agent acting for Priya", priya with { Human = false }, pending, 2, Verdict.Forbidden),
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
enum Verdict { Allow, Hidden, Forbidden, Refresh }

static class Approval
{
    public static Verdict Decide(Reviewer reviewer, Review request, int seen)
    {
        var visible = reviewer.Tenant == request.Tenant &&
            (reviewer.Assigned || reviewer.Id == request.Owner);
        if (!visible)
            return Verdict.Hidden;

        if (!reviewer.Human || reviewer.Id == request.Owner)
            return Verdict.Forbidden;

        if (!request.Pending || request.Revision != seen)
            return Verdict.Refresh;

        return Verdict.Allow;
    }
}
```

### Walk the decision table

1. **Read the control case.** Maya owns revision 2 and Priya is its assigned human reviewer. The result is `current terms -> Allow`.
2. **Change the requester.** Priya becomes the requester while retaining her assignment. Comparing stable identities now prevents self-approval. The result is Forbidden rather than Hidden, because Priya can already read her own request.
3. **Change the tenant.** The rule returns Hidden. The deployed lookup should already have excluded an out-of-scope resource.
4. **Combine denial with a stale revision.** Keep the different tenant and also supply an old revision. It must remain hidden rather than disclose current case details.
5. **Change only freshness.** An authorised reviewer with an old revision receives Refresh and can reopen the terms.
6. **Check the remaining refusals.** An unassigned manager gets Hidden, like a different tenant. An agent acting for Priya gets Forbidden: it can see the case but is not a human reviewer. A decision already made gets Refresh, because nothing at that revision is pending. The lesson stores nothing, so it tests a decision over facts, not a single committed approval.

The ordering of checks matters. Explaining a revision conflict to a caller who cannot read the case reveals information. An authorised conflict response and a non-disclosing denial are different public outcomes.

The Requests module applies the same table to saved cases in [ApprovalPolicy.cs](../../src/Modules/Requests/ServiceMind.Requests/Domain/ApprovalPolicy.cs). There, Assigned comes from a reviewer grant that the store keeps for each tenant. A missing case is Hidden too, so a caller cannot tell it apart from a case they may not see. The module's unit tests repeat these cases.

A passing table leaves a deliberate question. What if one of those facts changes after Allow?

## State the guarantee at commitment

Return to Maya’s database case (R42) before Priya approves it. The handler reads revision 1 and the policy permits Priya's attempt. Maya's edit then commits revision 2 before the approval write. Figure 6.2 follows that order.

```mermaid
sequenceDiagram
    accTitle: Figure 6.2
    accDescr: The approval handler loads pending revision 1 and policy permits an attempt. Maya's edit commits revision 2 first. The handler's conditional update changes zero rows. After rollback and a visibility check, Priya is told to reopen the current terms.
    participant P as Priya
    participant H as Approval handler
    participant R as Approval policy
    participant D as Requests database
    participant M as Edit slice
    P->>H: Approve R42 as displayed at revision 1
    H->>D: Load authorised review facts
    D-->>H: Pending revision 1
    H->>R: Evaluate reviewer and terms
    R-->>H: Allow conditional attempt
    M->>D: Commit permitted edit as revision 2
    H->>D: Change pending revision 1 to approved
    D-->>H: Zero rows changed
    H->>D: Roll back and recheck visibility
    H-->>P: Visible conflict, reopen current terms
```

*Figure 6.2. A correct policy result can become stale before the write. The final storage condition must prevent approval of the old terms.*

The port must preserve a narrow promise: accept only the expected pending revision under the required current local assignment, and save the decision with that transition. Chapter 9 owns the SQL, transaction and independent-connection experiment that establish those properties.

An optimistic write, in the sense of Chapter 4, detects a changed expected state when attempting the transition. A **lock** can coordinate competing access to a related record. Neither word is a complete design. The adapter needs to state which conditions it protects and how failure is reported.

Reviewer assignment is a separate mutable fact from request revision. ServiceMind requires a valid local assignment through commitment. Approval and revocation must therefore participate in an agreed ordering. The actual row-lock procedure belongs beside the concurrency implementation in Chapter 9.

A remote directory introduces another boundary. A local database cannot lock its state. The application must choose an accepted freshness or authority protocol instead of implying that a recent lookup removes every race.

## Verify the two sides of the boundary

The policy and adapter need different evidence.

| Exercise | What it establishes | What it leaves open |
| --- | --- | --- |
| Pure C# decision table | Outcomes from supplied facts and check ordering | Identity provenance and competing writes |
| Storage adapter integration | Conditional transition, rollback and conflict semantics | Whether the caller supplied valid authority |
| Application operation test | Access, policy and persistence work together | Behaviour of an untested external provider |
| HTTP mapping test | Public status and body for each classified result | Guarantees hidden by a fake store |

A negative application test should inspect effects. A response that says denied after inserting a decision record is still wrong. An adapter fake that always saves cannot reveal the race in Figure 6.2.

Do not require every test to cross every boundary. Use the smallest exercise that can establish the promise, then connect them through the actual operation. The eight-case table is quick to understand; the independent-connection test is needed for a different question.

### Review a proposed shortcut

An engineer puts all approval conditions in an HTTP filter. That filter may be able to establish identity and broad route permission, but another entry adapter can miss it. A database trigger may preserve selected storage conditions while lacking the caller relationship needed to explain authority.

Locate each decision using the table above. Keep one policy owner and a storage contract that preserves its mutable conditions. A new adapter should reuse the application operation rather than duplicate its rules.

## Run, expect, break

**Run.** Save the listing from "Run the approval policy without infrastructure" as ApprovalLesson.cs in an empty directory outside another project, then run it from that directory.

```powershell
dotnet run --file ApprovalLesson.cs
```

**Expect.** Eight verdicts and no exception. Compare the two cases with an old tab:

```text
different tenant, old tab -> Hidden
old browser tab -> Refresh
```

**Break.** In `Approval.Decide`, move the two lines `if (!request.Pending || request.Revision != seen)` and `return Verdict.Refresh;` above the `var visible` line, then run it again. The fourth line becomes `different tenant, old tab -> Refresh`, and the program stops with `System.InvalidOperationException: different tenant, old tab`. A Finance manager would now learn that the case exists and has changed. That is the disclosure the walk-through warns about when it says the ordering of checks matters.

The approval slice now has an understandable inner policy and an explicit outer promise. The next question is broader: who may write the case when Analysis, Fulfilment and Timeline collaborate? Chapter 7, *Designing a modular monolith*, turns these local boundaries into module ownership.

[Book contents](../CONTENTS.md) · [Previous chapter](05-understanding-vertical-slice-architecture.md) · [Next chapter](07-designing-a-modular-monolith.md)
