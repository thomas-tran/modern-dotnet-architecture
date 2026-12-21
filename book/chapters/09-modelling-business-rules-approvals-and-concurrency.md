# Chapter 9. Modelling business rules, approvals and concurrency

Priya opens a request for seven days. While she reads it, Maya changes the duration to three. Priya clicks **Approve** on the older screen. The server knows Priya is the right reviewer. It still needs to check which version she saw before it saves the decision.

A business rule, as Chapter 1 defined it, decides whether terms or an action are acceptable. Chapter 6 called a condition that accepted business state must preserve an invariant. ServiceMind's approval invariant requires that a human approval refer to the current complete terms and an authorised reviewer. Preserving it becomes harder when two users act at the same time.

**Concurrency** means that operations overlap in time. Their reads, decisions and writes can interleave. A reviewer can read a case, an employee can edit it, and the reviewer can then attempt approval using the earlier view.

## Understand state and version

**State** describes the application’s recorded condition, such as pending review or approved. A **state transition** changes that condition through an allowed operation. A revision, Chapter 1's review revision, identifies a particular set of reviewable terms. A **guard** is a condition that must still hold when the transition is attempted.

Approval therefore needs more than a check that the requested duration is permitted. It needs an expected revision and a pending-review state at the write. If another operation changed either, the application must decline that transition or follow a separately defined workflow.

A **race condition** occurs when the outcome depends on an interleaving the implementation has not handled correctly. A classic example is reading revision 1, deciding it may be approved, then saving Approved after another connection has replaced the terms with revision 2.

## Define transactions and concurrency control

Chapter 1 introduced a transaction as a group of changes that must become durable together. In a database it is a unit of work, and its atomicity, defined in Chapter 4, means those changes commit together or roll back together. An approval’s state change and its decision record belong together, so a failure between them must leave neither partially accepted.

A transaction also has an **isolation level** that affects how it interacts with other transactions. Atomicity alone does not ensure a previously read revision is still current. The update needs an appropriate condition, lock or other concurrency mechanism.

Optimistic concurrency, introduced in Chapter 4, lets anyone read without reserving the record for the human reviewer and makes the later write conditional on the version it expects. A conditional update succeeds only if the current record still meets that expectation. A losing operation receives a conflict and can refresh.

**Pessimistic concurrency** reserves or locks relevant data while a short transaction completes. It can be appropriate for a local reviewer-grant row that must remain valid through commit. Holding a database transaction open while a person reads a page would create a much longer reservation with abandonment and contention costs.

A **lost update** happens when one writer overwrites a change without detecting it. A **stale decision** accepts older knowledge as though it described the current terms. ServiceMind’s expected revision and state predicates protect the meaning of approval as well as the number of recorded decisions.

## Distinguish concurrency from a retry

A **retry** repeats an attempt after a failure or uncertain response. A scoped idempotency key, which Chapter 11 designs, identifies the intended interaction so its accepted result can be recovered. This is different from asking whether the displayed revision is still current.

The expected revision and the idempotency key serve different purposes. The revision identifies what Priya reviewed. The key lets an authorised caller recover the result of a particular completed HTTP operation. A repeat must preserve both meanings. We will first demonstrate the conditional write, then show where the receipt used for response recovery fits.

## Exercise two different schedules

The stale-browser schedule starts with Priya opening revision 1 at 09:02. Maya commits revision 2 at 09:03. Priya attempts the old revision at 09:04.

Chapter 6 examined a narrower race: the handler loaded and permitted revision 1 before Maya's edit committed. Both schedules need a condition at the write. Only Chapter 6's race defeats a freshness check made when the handler starts, because the edit commits after that check.

The C# and SQLite experiment later in this chapter makes conditional writes, rollback and competing decisions reproducible. The module's PostgreSQL adapter has to meet the same cases under its own isolation and locking behaviour.

## Reproduce the stale approval over HTTP

Continue from Maya’s database case (R42), where Chapter 5 saved the seven-day terms as revision 1. Run these commands in a second PowerShell terminal while the Requests host from Chapter 5 is listening on `artifacts/reader-r42.db`.

1. **Open Priya's view.** Inspect the revision she will send back with her decision.

   ```powershell
   $base = 'http://127.0.0.1:5081/requests'
   $maya = @{ 'X-Lab-Actor' = 'maya' }
   $priya = @{ 'X-Lab-Actor' = 'priya' }
   Invoke-RestMethod "$base/R42" -Headers $priya
   ```

2. **Change the reviewed terms as Maya.** Submit three days with expected revision 1. Keep Priya's earlier review value at 1.

   ```powershell
   $threeDays = @{ expectedRevision = 1; days = 3 } | ConvertTo-Json
   Invoke-RestMethod "$base/R42/terms" -Method Put -Headers $maya -ContentType 'application/json' -Body $threeDays
   ```

3. **Send the stale approval.** PowerShell reports the HTTP 409 response as an error, and its problem details body carries `"reason":"request-changed"`. Read R42 again and check that revision 2 is pending and that its decision identifier is empty.

   ```powershell
   $oldReview = @{ expectedRevision = 1 } | ConvertTo-Json
   Invoke-RestMethod "$base/R42/approval" -Method Post -Headers $priya -ContentType 'application/json' -Body $oldReview
   ```

4. **Approve the revision Priya now sees.** Read the terms before changing the command to expected revision 2. The response shows state approved and includes the new decision and operation identities. The lab generates random identifiers; the book calls them D4 and O7. Another attempt to create an approval for revision 2 returns a conflict. The current case can be read independently.

   ```powershell
   $currentReview = @{ expectedRevision = 2 } | ConvertTo-Json
   Invoke-RestMethod "$base/R42/approval" -Method Post -Headers $priya -ContentType 'application/json' -Body $currentReview
   ```

The acceptance script sends two concurrent approval requests and requires one success and one conflict. It also cancels the case and restarts the app to verify that cancellation and the original decision survive together. The console exercise below lets you stop inside the write and inspect which changes SQLite rolled back. [Requests acceptance test](../../scripts/Test-Requests.ps1)

## Give each business fact a stable meaning

A case is the continuing request. Its identity lets Maya find it after an edit. A review revision identifies a complete set of terms. A decision records an authorised reviewer’s acceptance of that revision. An operation identifies an allocation to be performed as a consequence.

Read the records in order. Maya’s database case is R42. Revision 2 contains the three-day terms. D4 is the decision recording that Priya approved those terms. O7 identifies the work owed as a result, allocating one database. If another copy of the instruction arrives, both copies still refer to that same allocation.

Figure 9.1 is an **entity–relationship diagram**, or **ER diagram**. A box names a kind of stored record; its listed fields describe that record. Marks at each line end give the **cardinality**, the permitted number of related records. A circle means zero is allowed, a bar means one, and a fork means many. The paired marks express a minimum and maximum: `||` means exactly one, `o|` zero or one, and `o{` zero or many. Read CASE to REVISION as one case preserving zero or more term revisions. [Relationship notation](https://mermaid.js.org/syntax/entityRelationshipDiagram.html)

The raw input has its own version. Maya may change an ambiguous sentence before complete terms exist. Analysis returns a suggestion associated with the version it read. Requests accepts only a current candidate. If an edit makes the existing terms uncertain, withdraw the case from review while clarification proceeds. Keeping the previous revision number while changing state to awaiting terms ensures an old approval fails its pending-state guard.

```mermaid
erDiagram
    accTitle: Figure 9.1
    accDescr: Each case preserves zero or more revisions. Each revision refers to one case and can receive at most one decision. One decision can initiate several operations. A revision holds service and duration, and its decision records the exact revision and reviewer.
    CASE ||--o{ REVISION : preserves
    REVISION ||--o| DECISION : receives
    DECISION ||--o{ OPERATION : initiates
    CASE {
        string tenant
        string id
        int input_version
        int review_revision
        string state
    }
    REVISION {
        string case_id
        int revision
        string service
        int duration_days
    }
    DECISION {
        string id
        string case_id
        int approved_revision
        string reviewer_id
    }
```

*Figure 9.1. Logical relationships distinguish the continuing case, immutable terms and recorded decision. The operation relationship anticipates Part III. Each persisted identity also belongs to a tenant.*

An operation row can be absent while its instruction waits for delivery. The zero-or-many mark allows that interval; it does not permit losing the obligation. Chapter 12 retains the instruction before Chapter 13 creates the receiving job. Field types here are logical notes, not SQL schema declarations. The companion stores review_revision as 0 while complete terms are absent.

For the first reference workflow, material terms are the resource and duration. Changing either while pending creates a new review revision. Once approved, the workflow requires cancellation and a linked new request before changing terms. This policy keeps the first implementation’s decision history unambiguous. A later amendment flow could retain the case identity while introducing review rounds and additional rules.

## State the invariant before writing the handler

The approval invariant requires an authorised human reviewing the current complete terms. Break that requirement into facts a test can vary.

| Required fact | Trusted source | Protection at the write |
| --- | --- | --- |
| Caller is a human reviewer | Verified entry context and declared access | Deny agents before the approval handler |
| Correct tenant and assignment | Scoped case lookup and local grant | Preserve the relevant grant through commit |
| Reviewer is distinct from requester | Stable identities in trusted records | Evaluate against the selected case |
| Terms are complete and permitted | Current revision and catalogue policy | Invalidate review when terms cease to be current |
| Reviewed revision is still pending | Expected revision supplied by the review page | Conditional state transition |
| Decision belongs to that transition | The revision the conditional transition matched | Insert decision and commit together |

A pure function can check the supplied facts, as the Chapter 6 example demonstrates. Persistence must still protect facts that another operation can change after the function returns. A test double that always accepts Save removes precisely the race we need to examine.

Policy evolution adds a time question. Which version of the catalogue did Priya rely on, and must a pending allocation satisfy current policy too? Record the decision context and define execution policy explicitly. Historical records should continue to explain the terms reviewed even after the catalogue changes.

## Choose optimistic concurrency for human review

Three plausible approaches exist. The UI can disable an old button after observing an update. That helps the reviewer but leaves a gap between the last browser check and the server write.

The application could hold a lock while Priya reviews. Human review may take minutes or be abandoned. A database transaction is an inappropriate session mechanism for that wait. An explicit **review lease**, a time-bounded claim to perform a review, could be designed. It would need expiry, ownership and recovery rules.

ServiceMind instead sends an expected revision with approval. The database accepts the change only while the case remains in the reviewable state at that revision. This is the optimistic concurrency described above. Readers do not reserve the record. Conflicting writers discover at the final transition that the state has moved. Figure 9.2 traces the stale schedule from the start of this chapter.

```mermaid
sequenceDiagram
    accTitle: Figure 9.2
    accDescr: Priya opens seven-day revision 1. Maya commits three-day revision 2 while Priya's page remains open. The approval attempt still names revision 1, so the guarded update changes no row and the API asks Priya to reopen the review.
    participant P as Priya
    participant A as Requests API
    participant M as Maya
    participant D as Database
    P->>A: Open R42
    A->>D: Read permitted current terms
    D-->>A: Revision 1, seven days
    A-->>P: Revision 1, seven days
    M->>A: Edit to three days
    A->>D: Commit revision 2
    P->>A: Approve expected revision 1
    A->>D: Approve only pending revision 1
    D-->>A: No row changed
    A-->>P: Conflict, reopen the review
```

*Figure 9.2. The edit wins first. Approval of the old revision creates no decision. Priya must read the current terms before choosing whether to approve.*

The revision is evidence of what the browser displayed. It supplies no authority by itself. Resolve caller and tenant independently, then check resource access before returning any detail about a current revision.

## Put the condition inside the update

Run the stale-tab example with two connections on paper. Connection A reads revision 1. Connection B saves revision 2. A then executes an update that checks only the case ID. Both statements can succeed, leaving the case approved even though nobody reviewed the three-day terms. Put the displayed revision in the update itself and trace the same order again. This time A changes zero rows. That row count is the point where the program learns that Priya needs to reopen the case.

**SQL**, Structured Query Language, expresses operations over relational records. A **conditional update** changes only rows satisfying its predicates. A **unique constraint** rejects a second record with the same constrained key.

```sql
UPDATE requests.cases
SET state = 'approved'
WHERE tenant_id = @tenant
  AND request_id = @request
  AND state = 'pending-review'
  AND review_revision = @expected
RETURNING review_revision;
```

The @names are values the database adapter supplies as parameters, not literal identifiers to paste unchanged into a SQL console. This command is the state transition in the Requests module's PostgreSQL adapter, and it runs inside the approval transaction. The parameters come from trusted tenant context, the route and the displayed revision. A returned row means this statement made the transition, at exactly the expected revision. The handler records that revision in the immutable decision. If that insert fails, the transaction rolls back the state change. [PostgreSQL adapter](../../src/Modules/Requests/ServiceMind.Requests/Persistence/PostgreSql/PostgreSqlRequestsStore.cs)

At PostgreSQL’s Read Committed level, an update can wait for another writer and then re-evaluate its condition against the updated row. The expected-state and revision predicates are therefore essential. More complex invariants across several rows may need additional locks, constraints or serializable transactions with whole-transaction retries. Choose and test the mechanism for the actual invariant. [PostgreSQL transaction isolation](https://www.postgresql.org/docs/current/transaction-iso.html)

A unique constraint on tenant, case and approved revision prevents a second decision for the same approved terms in this first design. The module's decisions table goes further: its key is tenant and case, so a case holds at most one decision. Either constraint complements the conditional transition. It cannot repair a decision inserted outside the transaction or establish that the caller had review authority.

Zero affected rows has several meanings. The case can be absent, hidden, edited, cancelled or already approved. Re-evaluate permitted visibility before mapping the public result. An authorised reviewer can receive a 409 and an instruction to reopen. A hidden case receives the same documented outward response as a missing case. The response must avoid disclosing terms the caller cannot read.

**Alternatives.** A team that already standardises on Entity Framework Core (EF Core) can keep the same guarantee in two ways. With the revision configured as a concurrency token, `SaveChanges` adds the expected value to its UPDATE and throws `DbUpdateConcurrencyException` when no row changes. `ExecuteUpdateAsync` bypasses the change tracker, so it applies no concurrency token by itself: put the expected state and revision in its `Where` clause and check that exactly one row changed. This book keeps the SQL visible so the condition that protects approval stays on the page. Whichever form you choose, the same stale-revision and competing-approval tests must pass. [Concurrency with ExecuteUpdate](https://learn.microsoft.com/ef/core/saving/execute-insert-update-delete#concurrency-control-and-rows-affected)

## Run the database experiment

Use the companion's `ServiceMind.Lessons` console project. It targets .NET 10 and runs independently of the eligibility web host. From the repository root, check the SDK and build the project.

```powershell
dotnet --version
dotnet build src/ServiceMind.Lessons -c Release
```

Expect a 10.x SDK and a successful build. Restore downloads the pinned `Microsoft.Data.Sqlite` 10.0.16 package and its dependencies using the companion's NuGet.Config. **SQLite** is an embedded database: it stores these records in a local file without a database server. Microsoft.Data.Sqlite supplies .NET connections, commands and transactions; it can be used directly without Entity Framework. [Microsoft.Data.Sqlite](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/)

The complete lesson below is `src/ServiceMind.Lessons/ApprovalRaceLesson.cs`. Chapter 4 ran it to show three properties that no interface signature can state; here we read how it establishes them. Run the checked-out source rather than pasting the class into the web project.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- race
```

The command creates a temporary database and removes it after closing its connections. No PostgreSQL or Docker service is needed. Its three output lines report stale-review rejection, rollback and one committed winner. A check throws `LessonFailure` when an invariant is false; these checks remain active in Release builds.

Several small helpers are shared by the persistence lessons. `LabSql.Open` opens a connection with a ten-second command timeout and pooling disabled, so disposed connections release the temporary file. `LabSql.Execute` creates a command, attaches the supplied transaction, binds named `$parameters` to separate values and returns affected rows. `Scalar` reads one value; `Count` inspects the lesson's fixed table names. `TemporaryLab` owns a uniquely named temporary directory and removes only that directory. Inspect their complete implementation in [LessonSupport.cs](../../src/ServiceMind.Lessons/LessonSupport.cs).

In C#, `using var` disposes its resource at the end of the enclosing scope. A transaction disposed before `Commit` rolls back. `BeginTransaction(deferred: false)` starts an immediate SQLite write transaction. `Barrier(2)` releases the two workers after both reach the same point; each worker opens its own connection. The `omitRevisionGuard` argument lets the `race-without-revision-guard` command reproduce the broken version without editing the source. [SQLite transaction behaviour](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/transactions)

The fixtures assume an already authorised reviewer. SQLite serialises writers, while PostgreSQL has different locking and isolation behaviour. The module's PostgreSQL adapter must pass the same acceptance cases on its own implementation. Its integration tests, which run the module's code against a real database engine, check them against PostgreSQL in a container and against the module's SQLite adapter without Docker. Chapter 26 develops that kind of test.

```csharp
namespace ServiceMind.Lessons;

internal static class ApprovalRaceLesson
{
    public static string Approve(string path, int expected, string reviewer,
        bool interrupt = false, Barrier? barrier = null, bool omitRevisionGuard = false)
    {
        using var connection = LabSql.Open(path);
        if (barrier is not null && !barrier.SignalAndWait(TimeSpan.FromSeconds(10)))
            throw new TimeoutException("Competing writer did not arrive.");
        using var transaction = connection.BeginTransaction(deferred: false);
        var revisionGuard = omitRevisionGuard
            ? "AND $revision IS NOT NULL"
            : "AND revision=$revision";
        var changed = LabSql.Execute(connection, transaction, $"""
            UPDATE cases SET state='approved'
            WHERE tenant=$tenant AND id=$case {revisionGuard} AND state='pending-review'
            """, ("$tenant", "Inventory"), ("$case", "R42"), ("$revision", expected));
        if (changed == 0) return "conflict";
        LabSql.Execute(connection, transaction,
            "INSERT INTO decisions VALUES ($tenant,$case,$revision,$reviewer)",
            ("$tenant", "Inventory"), ("$case", "R42"),
            ("$revision", expected), ("$reviewer", reviewer));
        if (interrupt) throw new InterruptedLesson("Failure before commit.");
        transaction.Commit();
        return "approved";
    }

    public static void Run(bool omitRevisionGuard = false)
    {
        using var lab = new TemporaryLab();
        var path = lab.DatabasePath;
        using (var connection = LabSql.Open(path))
            LabSql.Execute(connection, null, """
                CREATE TABLE cases (
                    tenant TEXT NOT NULL, id TEXT NOT NULL,
                    revision INTEGER NOT NULL, state TEXT NOT NULL,
                    PRIMARY KEY (tenant,id));
                CREATE TABLE decisions (
                    tenant TEXT NOT NULL, case_id TEXT NOT NULL,
                    revision INTEGER NOT NULL, reviewer TEXT NOT NULL,
                    UNIQUE (tenant,case_id,revision));
                INSERT INTO cases VALUES ('Inventory','R42',1,'pending-review');
                UPDATE cases SET revision=2 WHERE tenant='Inventory' AND id='R42';
                """);
        Check.That(Approve(path, 1, "Priya", omitRevisionGuard: omitRevisionGuard) == "conflict",
            "A stale review was accepted.");
        using (var connection = LabSql.Open(path))
            Check.That(LabSql.Count(connection, "decisions") == 0,
                "A rejected review left a decision.");
        Console.WriteLine("Stale review: no decision.");

        Check.Throws<InterruptedLesson>(() => Approve(path, 2, "Priya", interrupt: true));
        using (var connection = LabSql.Open(path))
        {
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT state FROM cases")! == "pending-review",
                    "Rollback lost the pending state.");
            Check.That(LabSql.Count(connection, "decisions") == 0, "Rollback left a decision.");
        }
        Console.WriteLine("Rollback: pending case and no decision.");

        using var barrier = new Barrier(2);
        var first = Task.Run(() => Approve(path, 2, "Priya", barrier: barrier));
        var second = Task.Run(() => Approve(path, 2, "AnotherReviewer", barrier: barrier));
        if (!Task.WaitAll([first, second], TimeSpan.FromSeconds(25)))
            throw new TimeoutException("Competing approvals did not finish.");
        var results = new[] { first.Result, second.Result }.Order().ToArray();
        Check.That(results.SequenceEqual(["approved", "conflict"]),
            "Expected one winner and one conflict.");
        using (var connection = LabSql.Open(path))
        {
            Check.That(LabSql.Count(connection, "decisions") == 1, "Expected one decision.");
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT state FROM cases")! == "approved", "Winner was not committed.");
        }
        Console.WriteLine("Competing approvals: one decision.");
    }
}
```

### Follow the experiment step by step

1. **Read the fixture.** R42 begins at revision 1 in pending-review. There is no decision. The composite case key includes tenant.
2. **Commit an edit first.** The editor changes the current revision to 2. Approving revision 1 changes no rows, so the program asserts zero decisions.
3. **Interrupt a valid write.** Approval of revision 2 updates the case and inserts a decision, then raises an exception before Commit. Disposing the uncommitted transaction rolls back both changes. Inspecting only the exception would miss a faulty partial commit, so the program checks both tables.
4. **Release competing writers.** The barrier makes two independently connected workers attempt revision 2. One obtains the write transaction first. Its successor sees an already approved case and returns conflict.
5. **Check the business result.** One approved result and one conflict are necessary. The final assertions also require exactly one decision and an approved case.
6. **Repeat the run.** A new temporary database makes the fixture independent of previous results. The winning reviewer may differ. The invariant must hold in either order.

Now open src/ServiceMind.Lessons/ApprovalRaceLesson.cs, delete `AND state='pending-review'` from the UPDATE and run `race` again. Both writers can update revision 2. The first two lines still print. The second decision insert then violates the unique constraint, and the run fails with an AggregateException whose message includes `UNIQUE constraint failed`. The constraint caught a duplicate, but the application no longer produces the documented conflict result through its intended guard. Restore the predicate, for example with `git restore src/ServiceMind.Lessons/ApprovalRaceLesson.cs`.

The companion also supplies a controlled missing-revision variant.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- race-without-revision-guard
```

It must exit unsuccessfully with `LessonFailure: A stale review was accepted.` A test of only the final decision count could miss this incorrect acceptance. Run `race` again to return to the guarded implementation.

## Pause on what the guard settles

The stale approval is now reproduced three ways: over HTTP, in the SQL and in the database experiment. In each, Priya's approval succeeds only while the case is still pending review at the revision she read. The condition sits inside the update, so a competing write cannot slip between the check and the change. The loser receives a conflict and reopens the case, and no decision is recorded for terms nobody reviewed.

That protects the case terms and nothing else. The rest of the chapter asks what else an approval depends on: Priya's own assignment, a retry that repeats an earlier click, cancellation and replacement, the three counters that keep versions apart and the history needed to explain the decision later.

## Preserve the reviewer grant through commit

A matching revision protects the case terms. Priya’s assignment is another mutable record. If revocation commits while approval is in progress, the team needs a policy for which action wins.

The reference design requires a valid local assignment through commit. The module's PostgreSQL adapter reads the reviewer's grant row `FOR SHARE` inside the approval transaction, before the case transition. A revocation that updates or deletes that row must wait for the lock. The companion has no revocation operation. Any revocation path must take the same lock order as approval and keep its transaction short.

If revocation commits first, approval observes the inactive grant. If approval holds the lock first and commits, its decision precedes revocation in the recorded order. A later execution check can still refuse provisioning under the current policy.

An external directory introduces a different consistency boundary. A database transaction cannot lock an arbitrary remote directory’s state. Define the freshness accepted for a local grant or use a protocol that supplies the stronger decision required. Performing a remote lookup immediately before saving still leaves a window between systems. Test the chosen authority arrangement in PostgreSQL with separate connections so a concurrent grant change can compete with approval.

## Distinguish a retry from a new decision

A browser can lose the response after approval commits. Retrying the same HTTP operation should not require a second approval or create a second decision. That needs a receipt, which Chapter 11 designs. The expected revision alone returns a conflict on a repeat. [Approval handler](../../src/Modules/Requests/ServiceMind.Requests/Features/ApproveRequest.cs)

## Define cancellation and replacement

Figure 9.3 shows the states a case moves through and where cancellation can end it.

```mermaid
stateDiagram-v2
    accTitle: Figure 9.3
    accDescr: A case starts AwaitingTerms. Accepting complete terms moves it into PendingReview, where another material revision can replace the current terms. In the target design, terms that become uncertain move it back to AwaitingTerms. An authorised decision moves it to Approved. It moves to Ready once Requests has accepted a current provider outcome for every task the case requires. Cancellation can leave AwaitingTerms, PendingReview, Approved or Ready.
    [*] --> AwaitingTerms
    AwaitingTerms --> PendingReview: Accept complete terms
    PendingReview --> PendingReview: New material revision
    PendingReview --> AwaitingTerms: Terms become uncertain (target design)
    PendingReview --> Approved: Authorised current decision
    Approved --> Ready: Every required outcome accepted
    AwaitingTerms --> Cancelled: Cancel
    PendingReview --> Cancelled: Cancel
    Approved --> Cancelled: Cancel and preserve history
    Ready --> Cancelled: Withdraw availability and arrange release
```

*Figure 9.3. Cancellation does not erase the approval history. Provider and release operations have their own states. The return to AwaitingTerms belongs to the target design; the companion's Requests module does not implement it. Ready waits until Requests has accepted a provider outcome for every task the case requires, not only the first to arrive. Part III delivers those outcomes, and Chapter 24 adds a Blocked state for expired evidence.*

This is a **state diagram**, not a sequence of calls. A filled circle marks entry into the model. An arrow connects an allowed current state to its next state; its label names the triggering action or condition. Follow one path for a history rather than reading every arrow as work that always occurs.

When cancellation wins before approval, the pending-state predicate prevents the decision. When approval commits first, cancellation is a subsequent command. It preserves the decision and records the new cancellation state. If allocation is outstanding, the application must also communicate cancellation and reconcile any late success.

Those consequences take us beyond a local row update. Part III records the outgoing work in the approval or cancellation transaction and traces its delivery. Until then, the correct local write establishes who approved which terms. It cannot establish that a database exists or that a provider has stopped.

## Make the observed ordering explainable

A race test should avoid depending on arbitrary sleeps. A delay of a few milliseconds may make one thread win on a laptop and fail to reproduce the same ordering on a busy CI agent. The barrier in the exercise coordinates the start of the competing attempts, while the database chooses the writer order.

For a PostgreSQL integration test, use explicit synchronisation points around the operations being investigated. One connection can hold the relevant transaction while another begins its conditional update. Release the first only after the test has established the intended competing state. Bound every wait so a broken lock order causes a diagnostic failure instead of hanging the suite.

Inspect both results and state. A losing connection that receives a timeout may have avoided a duplicate by accident. The expected application contract is a handled conflict after the winner commits. A test should distinguish that behaviour from an unhandled unique violation, a deadlock or a connection failure.

The reverse ordering matters too. If the approval commits before Maya’s edit, the edit operation must observe that the case is approved and follow the chosen cancellation-and-replacement policy. Merely testing stale approval after a successful edit leaves the opposite write path unprotected.

An edit is also a guarded command. It needs current requester authority, an expected version and a state in which its change is allowed.

## Keep the three counters distinct

An **input version** identifies source text. A review revision, as Chapter 1 defined it, identifies accepted material terms. A **case-state version** orders accepted changes to the case's published state. Their counters need not advance together.

A spelling correction can invalidate an analysis attempt while leaving agreed terms unchanged under the chosen policy. Changing duration creates new terms. Accepting readiness or cancellation changes case state while the reviewed three-day terms remain historical. Figure 9.4 shows which earlier result each counter makes stale.

```mermaid
flowchart TB
    accTitle: Figure 9.4
    accDescr: A source-text change invalidates earlier analysis through the input version. A change to accepted terms invalidates an earlier review through the review revision. An accepted progress change makes an older status snapshot stale through the case-state version.
    subgraph Input[Source text changes]
        direction LR
        I[Input version] --> IS[Older analysis becomes stale]
    end
    subgraph Terms[Accepted terms change]
        direction LR
        R[Review revision] --> RS[Older review becomes stale]
    end
    subgraph Progress[Accepted state changes]
        direction LR
        V[Case-state version] --> VS[Older snapshot becomes stale]
    end
    Input ~~~ Terms
    Terms ~~~ Progress
```

*Figure 9.4. Three counters protect three different promises. Matching one version cannot establish freshness at another boundary.*

Test these changes independently before choosing the schema. The case-state version becomes important when Chapter 14 applies status snapshots that arrive out of order.

## Retain enough history for a later explanation

Priya may need to explain her decision after Maya has left the team. Preserve the reviewed resource, duration, revision and decision time, together with stable actor identity and the policy context the organisation requires. A display name can change and should remain presentation information.

History also assists recovery. When a provider reports a seven-day allocation for a three-day approval, the operator needs the original accepted terms and the exact operation sent. Rewriting the historical decision to match the provider’s output would make the current screen appear consistent while concealing the defect.

Retention and privacy introduce their own requirements. Keep only the evidence needed for the business and operating purpose, and control who may read it. A raw external credential may reveal substantially more than a minimal verified training receipt. Chapters 23 and 24 examine that choice. The concurrency model must preserve the reference to the evidence used without making every record a copy of the original presentation.

## Review the complete acceptance set

The module's integration tests run stale-revision, competing-approval and rollback cases against PostgreSQL. The application also needs tests for self-approval, wrong tenant, revoked assignment, invalid catalogue terms and a caller that lacks permission to read the case. HTTP tests verify that denials expose no private current state.

Inspect the winner as well as the loser: one decision must identify the exact accepted revision, and a rejected attempt must leave no partial record. Chapter 12 adds outgoing work to that same acceptance boundary.

## Run, expect, break

**Run.** After the Release build earlier in this chapter, run the guarded approval race from the repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- race
```

**Expect.** One line for each schedule that the step-by-step walkthrough explains.

```text
Stale review: no decision.
Rollback: pending case and no decision.
Competing approvals: one decision.
```

**Break.** Run the `race-without-revision-guard` variant with the same command. Its update keeps the tenant, case and pending-state predicates but replaces `AND revision=$revision` with a check that the parameter is present. It exits with `LessonFailure: A stale review was accepted.` The very first check fails, before any competing writer starts, because Priya's approval of revision 1 changed a row that now held revision 2. That proves the state predicate alone cannot detect Maya's edit: both revisions were pending review.

Priya has reopened R42 and approved the three-day revision. The next person to need that fact is in a different part of the system. Fulfilment needs an instruction it can act on, while Timeline needs enough information to explain what happened. Chapter 10, *Commands, queries, events and their contracts*, asks what each recipient may infer from the message it receives.

[Book contents](../CONTENTS.md) · [Previous chapter](08-building-the-first-complete-feature-with-sinew.md) · [Next chapter](10-commands-queries-events-and-their-contracts.md)
