# Chapter 26. Testing the architecture

Chapter 25 made the local environment repeatable. A named Compose project keeps its volumes, every address is explicit, and a script can stop the broker while an approval is in flight. Oliver and Alex now get the same result from the same recipe. That shows an observation can be repeated. It does not show which change broke which promise.

The changed condition is ordinary development. A developer opens a pull request that shortens the approval update in the PostgreSQL adapter. The solution compiles, the demonstration still approves Maya's request R42, and the containers start cleanly. Priya needs a different answer: can her decision, D4, still attach to terms she never saw?

A **test** runs the application, or one part of it, against stated facts and fails when the result differs from the expectation. Every test costs time to write, run and keep. This chapter asks which test gives evidence for which architectural promise, and what that evidence costs. It teaches from the companion's xUnit v3 projects under `tests/` and the scripts under `scripts/`.

## Match each promise to a test that can fail

Earlier chapters made promises about R42. Write each one down before choosing a tool, because the promise decides what the test must control.

| Promise | Made in | Test that fails when it breaks | What the run needs | One local run |
| --- | --- | --- | --- | --- |
| Priya may approve only the revision she saw | 6 | `ApprovalPolicyTests` | Nothing but the module | 172 tests, 2.6 s |
| A retry returns D4 until its receipt expires | 11 | `RetryReceiptTests` | A SQLite file and a fake clock | Same project |
| One decision per revision when writers race | 9 | `PostgreSqlConditionalCommitTests` | Docker | 20 tests, 12.6 s |
| D4, the allocation instruction M9 and the approval fact E9 commit or roll back together | 12 | The same class | Docker | Same project |
| An agent is refused before any handler runs | 8 | `CallerTests` | An in-memory host | 67 tests, 2.6 s |
| Message names and versions do not change by accident | 10 | `ModuleMessageContractTests` | Reviewed JSON files | 9 tests, 1.3 s |
| Modules meet only through contracts | 7 | The architecture tests | Compiled assemblies | 17 tests, 2.9 s |
| A provider result that arrives after cancellation is released, not offered | 15 | `FulfilmentTests` | A SQLite file, and Docker for PostgreSQL | 32 tests, 13.1 s |
| An approval survives a broker outage, a repeated delivery and a database restart | 12, 13, 25 | `Test-ServiceMindProduction.ps1` | Docker and several processes | On demand |
| A model's suggestion helps more than it misleads | 16, 17 | A held-out evaluation | A model runner | Not automated |

The durations come from one Debug run on a developer machine, after the build. Their ratio matters more than their size.

A **unit test** supplies every collaborator itself. An **integration test** runs the code against a real engine, broker or host. The labels matter less than one question: what is the cheapest run in which the broken promise produces a different result? Figure 26.1 asks it in order of cost.

```mermaid
flowchart TB
    accTitle: Figure 26.1
    accDescr: Ask the cheapest question first. Supplied facts lead to a policy unit test, a wire shape or dependency rule to a snapshot or architecture test, and an HTTP reply to an in-memory host. Database ordering needs PostgreSQL in a container, recovery needs a script that stops RabbitMQ, and usefulness needs a model runner.
    Policy["Supplied facts decide it:<br>policy unit test"] --> Static["Wire shape or dependency rule:<br>snapshot or architecture test"]
    Static --> Http["What an HTTP caller sees:<br>in-memory HTTP test"]
    Http --> PG[("Engine ordering or rollback:<br>PostgreSQL integration test")]
    PG --> MQ["A dependency must fail first:<br>script that stops RabbitMQ"]
    MQ --> Model["A model's usefulness:<br>held-out model evaluation"]
    Model --> Stop[State the promise first]
    class PG store
    class MQ messaging
    class Model external
    class Stop refused
```

*Figure 26.1. Each question costs more to answer than the one before it. Stop at the first test that can fail when the promise breaks.*

## Decide the approval rule without a host

Chapter 6 wrote the approval rule as a pure function, `ApprovalPolicy.Decide`, over a reviewer, a review and the revision the reviewer saw. It reads no clock, database or HTTP context, so its test needs none of them.

```csharp
public sealed class ApprovalPolicyTests
{
    private static readonly Review PendingR42 = new("inventory", "maya", Revision: 2, Pending: true);
    private static readonly Reviewer Priya = new("inventory", "priya", Human: true, Assigned: true);

    [Fact]
    public void An_assigned_human_reviewer_may_approve_the_revision_they_saw()
    {
        Assert.Equal(Verdict.Allow, ApprovalPolicy.Decide(Priya, PendingR42, seen: 2));
    }

    [Fact]
    public void A_stale_revision_must_be_refreshed()
    {
        Assert.Equal(Verdict.Refresh, ApprovalPolicy.Decide(Priya, PendingR42, seen: 1));
    }
```

Each test is one row of Chapter 6's decision table. Nine test methods cover Allow, Refresh, Forbidden and Hidden, including the ordering that stops a reviewer in another tenant learning anything about the revision.

Remove `|| request.Revision != seen` from the policy and only `A_stale_revision_must_be_refreshed` fails, with `Expected: Refresh` and `Actual:   Allow`. The other 171 tests in the project still pass, and so do all HTTP and integration tests. The module test `Approval_of_a_stale_revision_conflicts` passes because the conditional commit refuses revision 1 on its own. Only the policy test watches the policy's revision check.

The same project also sends each operation through Sinew's dispatcher against a temporary SQLite file, so access declarations, handlers and SQL run as they do in the host. Those tests need time, because a decision records when it was made and a retry receipt expires. A **fake clock** is a `TimeProvider` that the test controls. The harness registers a `FakeTimeProvider`, from `Microsoft.Extensions.TimeProvider.Testing`, as the module's `TimeProvider`. The handler asks that provider for the time, so a test can move the clock instead of waiting.

```csharp
[Fact]
public async Task An_expired_receipt_no_longer_answers_the_retry()
{
    await lab.Approved(retryKey: "approve-r42");
    lab.Time.Advance(TimeSpan.FromHours(1));

    Expect.Changed(await lab.Approve(Actors.Priya, 2, "approve-r42"));
}

[Fact]
public async Task A_receipt_answers_until_it_expires()
{
    var approved = await lab.Approved(retryKey: "approve-r42");
    lab.Time.Advance(TimeSpan.FromMinutes(59));

    Assert.Equal(approved, Expect.Saved(await lab.Approve(Actors.Priya, 2, "approve-r42")));
}
```

Retention is one hour in this class. After 59 minutes, Priya's retry still returns the original decision. After one hour, it gets a conflict, like any repeated approval without a receipt. [Testing with FakeTimeProvider](https://learn.microsoft.com/dotnet/core/extensions/timeprovider-testing)

## Prove the conditional commit on PostgreSQL

Chapter 9 put the revision condition inside the `UPDATE` and required the adapter to pass stale, competing and rollback cases against PostgreSQL. A fake store cannot give that evidence, because the promise is about how a real engine orders two writers. A **test container** is a throwaway dependency container that test code starts and removes. Testcontainers for .NET, which Chapter 25 pointed to, provides them. The companion shares one PostgreSQL container across a test collection.

```csharp
public sealed class PostgresContainer : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17.6-alpine")
        .WithPassword("requests-test-only")
        .Build();

    public async ValueTask InitializeAsync() => await container.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await container.DisposeAsync();
```

Each test creates its own database in that container, so tests never see each other's rows. Testcontainers also starts a small reaper container that removes what the run leaves behind. The tests are written once, in an abstract class, and two subclasses choose the engine.

```csharp
/// <summary>The conditional-commit tests against a SQLite file: no Docker needed.</summary>
public sealed class SqliteConditionalCommitTests : ConditionalCommitTests
{
    protected override Task<Engine> CreateEngineAsync(CancellationToken ct) => Task.FromResult<Engine>(new SqliteEngine());
}

/// <summary>The conditional-commit tests against PostgreSQL in Testcontainers, with Sinew's PostgreSQL outbox.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PostgreSqlConditionalCommitTests(PostgresContainer postgres) : ConditionalCommitTests
{
    protected override async Task<Engine> CreateEngineAsync(CancellationToken ct) =>
        new PostgreSqlEngine(await postgres.CreateDatabaseAsync(ct));
```

The SQLite subclass runs without Docker, so every reader can run the same facts. It is not a substitute. The SQLite adapter begins every write with `BEGIN IMMEDIATE`, so SQLite serialises writers and the conditional update never meets a competitor. With `AND review_revision = $expected` removed from the SQLite update, every SQLite-backed test still passed. A race that the engine prevents cannot fail a test on that engine.

The PostgreSQL adapter uses the default Read Committed level. Two transactions can read the same revision, and a waiting `UPDATE` re-checks its condition against the row the other transaction committed, as Chapter 9 explained. The race tests provoke that schedule, and Figure 26.2 follows one round of it.

```csharp
[Fact]
public async Task An_approval_racing_new_terms_commits_against_one_revision_only()
{
    for (var round = 0; round < 5; round++)
    {
        var id = $"R{round}";
        await module.PendingAsync(id);

        var results = await RaceAsync(2, index => index == 0
            ? Approve(id, 2)
            : module.SendAsync(Actors.Maya, new ConfirmTerms(id, 2, 5)));

        var committed = await engine.ReadAsync(id, Token);
        if (results[0].Value is RequestOutcome.Saved)
        {
            RequestsModuleHost.Changed(results[1]);
            Assert.Equal(("approved", 2, 1), (committed.State, committed.Revision, committed.Decisions));
        }
        else
        {
            RequestsModuleHost.Changed(results[0]);
            RequestsModuleHost.Saved(results[1]);
            Assert.Equal(("pending-review", 3, 0), (committed.State, committed.Revision, committed.Decisions));
        }
    }
}
```

```mermaid
sequenceDiagram
    accTitle: Figure 26.2
    accDescr: Priya's approval and Maya's new terms both read revision 2. Whichever commits first wins. The other's conditional update changes no row and reports a conflict. The test then reads the committed rows itself.
    participant T as Race test
    participant A as Priya's approval
    participant M as Maya's new terms
    participant D as PostgreSQL test database
    T->>D: Save case pending at revision 2
    T->>A: Release at the barrier
    T->>M: Release at the barrier
    A->>D: Read case at revision 2
    M->>D: Read case at revision 2
    alt Maya's terms commit first
        M->>D: Revise to 3 only if open at 2, commit
        A->>D: Approve only if pending at 2
        D-->>A: No row changed
        A-->>T: Conflict, request changed
    else Priya's approval commits first
        A->>D: Approve only if pending at 2, add D4, commit
        M->>D: Revise to 3 only if open at 2
        D-->>M: No row changed
        M-->>T: Conflict, request changed
    end
    T->>D: Read state, revision and decisions
```

*Figure 26.2. The engine chooses the order. The test accepts either winner and requires that the loser leaves no trace.*

1. **Arrange one pending case.** Maya submits the case and confirms seven days, then three, so it is pending review at revision 2.
2. **Release both callers together.** A barrier holds two tasks until both are ready, which makes overlapping transactions likely rather than certain.
3. **Read the same revision.** Both transactions see revision 2, so Priya's policy check allows the attempt.
4. **Let the engine order the writers.** PostgreSQL locks the row for the first update. The other waits, then re-checks its condition against the committed row.
5. **Refuse the loser at the write.** The losing update changes no row, so its handler returns `request-changed`, which HTTP maps to 409.
6. **Read the outcome from another connection.** The test requires approved at revision 2 with one decision, or pending at revision 3 with none, for each of five cases.

The same class races eight approvals and requires one decision, two staged messages and seven conflicts. It races eight retries under one key and requires one decision and one receipt. It also races a cancellation against an approval and requires either no messages or all three. [ConditionalCommitTests.cs](../../tests/ServiceMind.Requests.IntegrationTests/ConditionalCommitTests.cs)

When an application already has an Aspire AppHost, `Aspire.Hosting.Testing` is the other route. Its `DistributedApplicationTestingBuilder` starts the whole application, resources and projects as separate processes, and the test calls it from outside. Its documentation says it cannot replace services in dependency injection and points to `WebApplicationFactory` for that. The companion has no AppHost, so the Requests tests own their container. [Aspire testing overview](https://aspire.dev/testing/overview/) · [Testcontainers PostgreSQL module](https://dotnet.testcontainers.org/modules/postgres/)

## Test the HTTP boundary in memory

Chapter 8 promised that Sinew refuses a caller kind before any handler runs, and the HTTP adapter promised stable problem details. `WebApplicationFactory<Program>`, from `Microsoft.AspNetCore.Mvc.Testing`, starts the real Requests host on an in-memory test server and gives the test an `HttpClient`. The companion's factory points the host at a temporary SQLite file. A startup filter stamps a loopback address on each request, because the test server leaves the remote address empty and the lab host refuses other callers.

```csharp
// The handler would answer 400 for this intake and 404 for this case. A 403 shows Sinew refused the caller kind
// before any handler ran.
[Theory]
[InlineData("POST", "/requests", """{"id":"","ticket":""}""")]
[InlineData("POST", "/requests/R404/approval", """{"expectedRevision":1}""")]
[InlineData("PUT", "/requests/R404/terms", """{"expectedRevision":0,"days":99}""")]
public async Task Agent_is_refused_before_the_handler_validates_or_looks_anything_up(string method, string path,
    string json)
{
    using var response = await api.SendJsonAsync(HttpMethod.Parse(method), path, "assistant", json);

    await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "caller-kind-not-allowed");
}
```

A handler would answer these requests with 400 or 404, because the intake is empty and R404 does not exist. A 403 with the reason `caller-kind-not-allowed` therefore shows that dispatch refused the assistant first. `Reply.ProblemAsync` checks the whole problem details shape: the `application/problem+json` media type, exactly five fields, a type link into RFC 9110 and the stable `reason` code that scripts match on.

Each test starts its own host, and the 67 tests still finish in seconds without Docker. They cannot see the race in Figure 26.2, because SQLite serialises their writes. [Integration tests in ASP.NET Core](https://learn.microsoft.com/aspnet/core/test/integration-tests)

## Freeze the wire contract

Chapter 10 kept an older reader working while a producer changed. A **contract test** checks the shape a producer emits without starting any consumer. A **snapshot** is a reviewed copy of that shape, stored beside the test.

```csharp
[Fact]
public void Module_messages_keep_their_name_version_kind_destination_and_payload()
{
    var contracts = new JsonArray();
    foreach (var (type, example, info, destination) in Messages)
    {
        var message = type.GetCustomAttribute<MessageAttribute>()
            ?? throw new InvalidOperationException($"{type.Name} has no [Message] attribute.");
        contracts.Add(new JsonObject
        {
            ["type"] = type.FullName,
            ["name"] = message.Name,
            ["version"] = message.Version,
            ["kind"] = typeof(IIntegrationEvent).IsAssignableFrom(type) ? "integration-event" : "event",
            ["destination"] = destination,
            ["payload"] = JsonNode.Parse(JsonSerializer.Serialize(example, info))
        });
    }

    Snapshot.Matches("module-messages", contracts);
}
```

The snapshot records each module message's wire name, version, kind, destination and an example payload. In a scratch copy, raising the approval fact E9's version from 1 to 2 failed the test:

```text
The module-messages wire contract changed. If the change is intended, raise the contract version where old readers break, then rewrite the snapshot with SERVICEMIND_UPDATE_SNAPSHOTS=1.
```

Even a deliberate change fails, so a person must rewrite the file and review the diff. A second test, `Recorded_payloads_still_deserialise`, reads the stored payloads back through today's serialiser. That is Chapter 10's older-reader question turned round: can today's code still read what yesterday's producer wrote?

The snapshots cover the version 1 messages of Requests and Fulfilment, including M9 and E9, the consumer each one reaches in the onboarding host, and the host's HTTP inputs. A third test fails when either contracts assembly declares a message the snapshot does not list.

## Turn dependency rules into fitness functions

An **architectural fitness function** is a check that gives an objective verdict on an architectural characteristic. The term comes from *Building Evolutionary Architectures*. An architecture test is a fitness function that fails the build. ArchUnitNET loads the compiled assemblies, so the rule below fails when a policy or domain type depends on a storage, web or messaging namespace.

```csharp
[Fact]
public void Policy_and_domain_types_do_not_depend_on_infrastructure()
{
    IArchRule rule = Types().That().HaveNameEndingWith("Policy")
        .Or().ResideInNamespaceMatching(@"\.Domain(\.|$)")
        .Should().NotDependOnAny(Types(true).That().ResideInNamespaceMatching(InfrastructurePattern()))
        .Because("Chapter 6 keeps the deciding rule free of storage, transport and web concerns");
    rule.Check(ServiceMindAssemblies.Architecture);
}
```

Other rules read assembly references and attributes. A module may reference another application assembly only through its `.Contracts` assembly or a shared kernel, a contracts assembly references no other application assembly, hosts never reference hosts, and every Sinew command and query carries an `[Access]` declaration. Each module sees the other only through its contracts: Fulfilment references `ServiceMind.Requests.Contracts`, Requests references `ServiceMind.Fulfilment.Contracts` for the resource outcomes it consumes, and Fulfilment is the only module that references the Azure SDK, because only its worker holds provider credentials.

Not every rule held when it was written. The onboarding demonstration used to share one database, and its stores touched tables that another component owned. Deleting the rule would have hidden those accesses, and fixing them all first would have blocked every other change. A **baseline allowlist** records the known violations, 17 entries when it was taken, so the rule becomes a ratchet. Moving Requests and Fulfilment into modules with their own schemas removed every entry, and a second rule now fails if the host's SQL names a module table at all.

```csharp
// Accesses to another component's tables that are still allowed. The first baseline listed seventeen. Moving
// Requests and Fulfilment into modules with their own schemas removed every one.
private static readonly string[] Baseline = [];
```

```csharp
[Fact]
public void Components_touch_other_components_tables_only_where_the_baseline_allows()
{
    var actual = CrossComponentAccess().ToHashSet(StringComparer.Ordinal);
    var added = actual.Except(Baseline).Order(StringComparer.Ordinal).ToArray();
    var removed = Baseline.Except(actual).Order(StringComparer.Ordinal).ToArray();
    Assert.True(added.Length == 0, "New access to another component's tables. Go through that component's contract instead:\n"
        + string.Join('\n', added));
    Assert.True(removed.Length == 0, "These baseline entries no longer occur. Delete them from the baseline:\n"
        + string.Join('\n', removed));
}
```

A new cross-component query fails the first assertion. A fixed violation fails the second until someone deletes its entry, so the list could only shrink until it was empty. A stale entry added in a scratch copy produced:

```text
These baseline entries no longer occur. Delete them from the baseline:
Data/RelayStore.cs (Messaging) reads timeline (Timeline)
```

This rule matches SQL keywords in source text, so a comment that mentions a table counts as a read. It is cheap and occasionally wrong. [Architectural fitness function](https://www.thoughtworks.com/radar/techniques/architectural-fitness-function) · [ArchUnitNET](https://github.com/TNG/ArchUnitNET)

## Inject faults inside the test, not the product

A recovery promise can fail only after something else fails. **Fault injection** makes a chosen dependency fail at a chosen point. Inside a transaction, the integration engine does it with a trigger.

```csharp
internal override Task FailStagingAsync(string messageType, CancellationToken ct) => ExecuteAsync($"""
    CREATE FUNCTION requests.fail_write() RETURNS trigger LANGUAGE plpgsql
    AS $$ BEGIN RAISE EXCEPTION 'outbox unavailable'; END $$;
    CREATE TRIGGER fail_staging BEFORE INSERT ON sinew.outbox
    FOR EACH ROW WHEN (NEW.message_type = '{messageType}') EXECUTE FUNCTION requests.fail_write();
    """, ct);
```

`A_failure_staging_the_second_message_rolls_back_the_first` installs that trigger for E9, which is staged after the case changed, D4 was inserted and M9 was staged. The test reads from a separate connection and requires the case still pending, no decision and an empty outbox. That is the check Chapter 12 asked for. A second trigger fails the receipt insert instead.

Process faults need running processes. `Test-ServiceMindDemo.ps1` uses the lab host's operator controls to pause the relay and lose a provider reply, then restarts the host. `Test-ServiceMindProduction.ps1` starts its own Compose project and the production host's roles. It stops RabbitMQ, approves an onboarding plan and requires the approval to wait in the outbox. After the broker returns, it dispatches a consumed notification again and requires one notification, not two. It holds a provider reply, cancels the plan, then lets the late success through and requires Requests to record it and the database to be released once. With `-VerifyLocalRecovery`, it also stops PostgreSQL and requires readiness to report 503, then 200 after the restart.

The scripts treat fault switches differently on purpose. The lab host maps `PUT /api/operator/controls` only in its demonstration profile, and the production script requires that route to return 404. In production, such a switch would let anyone holding an operator token pause the relay. A test needs no such endpoint, because the fault comes from outside the product: a trigger in a disposable database, or `docker compose stop rabbitmq` on a throwaway project. [Test-ServiceMindProduction.ps1](../../scripts/Test-ServiceMindProduction.ps1)

## Keep model evaluation out of the build gate

Chapters 16 and 17 judge a model on a frozen, labelled held-out set with a rubric agreed before the run, and pass its output through validators. The validators are deterministic, so they belong in CI: `Test-Companion.ps1` runs Chapter 17's saved candidate through them and requires the line `Saved sprint-end candidate: clarify`.

The model run itself does not belong in the build gate. Its output depends on the model artefact, settings and machine, and the CI runner has no model. A pull request should not fail because a model's answer drifted while the code stayed the same. Run the held-out comparison on a schedule or before changing the model, record the configuration beside each result, and treat a new critical error as a release decision for a person.

## Read what CI runs and what it leaves open

On every push and pull request, `dotnet.yml` builds the solution in Release with warnings as errors on an Ubuntu runner. It then runs `dotnet test --project` for every `tests/*/*.csproj`, records each failing project and fails the job at the end, so one red project cannot hide another. GitHub's Ubuntu runner image includes Docker, so the PostgreSQL tests run there too. A second workflow, on Windows, runs the demonstration script and `Test-Companion.ps1`. [dotnet.yml](../../.github/workflows/dotnet.yml)

A green run is evidence for the promises in the table, under the schedules the tests provoke. It leaves these open:

- **Delivery and outages.** Fulfilment's tests run its instruction handler inside a delivery transaction, so a rolled-back delivery leaves no job, but no .NET test runs a broker. The production script covers the onboarding inbox, broker outage, a late provider success and database restart, and neither workflow runs it.
- **Other schedules.** Five race rounds provoke some interleavings, not all.
- **Model usefulness.** No automated evaluation runs.

**Alternatives.** NetArchTest offers a fluent rule API like ArchUnitNET's, but `NetArchTest.Rules` has had no NuGet release since 1.3.2 in May 2021, so prefer ArchUnitNET for a new suite. Verify, through `Verify.XunitV3`, stores a `.verified` file per test and shows a diff when output changes. It fits when many tests compare large outputs; check its maintenance-fee terms for revenue-generating organisations first. Respawn resets a shared database by deleting rows in foreign-key order. It fits suites that reuse one database, whereas ServiceMind creates a database per test. Pact, through `PactNet`, records what a consumer expects and verifies the provider against it, including message interactions. It fits when another team owns the consumer, because a snapshot only freezes what the producer emits. [ArchUnitNET](https://github.com/TNG/ArchUnitNET) · [Verify](https://github.com/VerifyTests/Verify) · [Respawn](https://github.com/jbogard/Respawn) · [PactNet](https://github.com/pact-foundation/pact-net)

## Run, expect, break

**Run.** From the repository root, run the module tests, which need no Docker, then the integration tests with Docker running. Only the twelve PostgreSQL tests need Docker. Without it, add `--filter-class ServiceMind.Requests.IntegrationTests.SqliteConditionalCommitTests` to the second command to run the seven SQLite conditional-commit tests.

```powershell
dotnet test --project tests/ServiceMind.Requests.UnitTests
dotnet test --project tests/ServiceMind.Requests.IntegrationTests
```

**Expect.** Both runs end with `Test run summary: Passed!`, the first with `total: 172` and the second with `total: 20`.

**Break.** In `PostgreSqlRequestsStore.cs`, delete the line `AND review_revision = @expected` from `TryApproveAsync` and run the second command again. It reports `failed: 1` for `PostgreSqlConditionalCommitTests.An_approval_racing_new_terms_commits_against_one_revision_only`:

```text
  Assert.IsType() Failure: Value is not the exact type
  Expected: typeof(ServiceMind.Requests.Features.RequestOutcome+Conflict)
  Actual:   typeof(ServiceMind.Requests.Features.RequestOutcome+Saved)
```

Maya's new terms committed revision 3, and Priya's approval of revision 2 still changed the row, so D4 now sits on terms she never saw. The SQLite twin and the module tests still pass, so only a run with Docker can catch the change. Restore the line.

The suite now names the evidence behind each promise R42 depends on, and the gaps it leaves. Chapter 27, *Mapping the reference architecture to Azure*, moves the same responsibilities onto hosted services, where the broker, identities and network paths change and each promise needs its evidence again.

[Book contents](../CONTENTS.md) · [Previous chapter](25-building-a-reproducible-local-development-environment.md) · [Next chapter](27-mapping-the-reference-architecture-to-azure.md)
