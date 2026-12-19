# Chapter 5. Understanding Vertical Slice Architecture

Maya closes her laptop after clicking Submit. Tomorrow she expects to find a saved request. The eligibility query from Chapter 2 cannot supply that result. It calculates an answer and remembers no case.

An engineer suggests adding an insert to EligibilityHandler. Priya often checks several possible durations before choosing one. Should every check now create a request? The screen may look similar, but asking a question and accepting a submission promise different outcomes.

A **vertical slice** is the unit of Vertical Slice Architecture, introduced in Chapter 3: it groups the code for one application operation from input through behaviour to result. It keeps that operation's contract and failure paths together. The slice can contain several files and call shared rules owned by its module.

## Choose the boundary by the promise

A layer groups a kind of technical responsibility. A slice groups an intention a caller can express. The two arrangements answer different navigation questions. Inside a slice, input translation, policy and storage remain distinct responsibilities.

Cohesion, introduced in Chapter 1, gives us a practical test. Pieces belong together when they change for the same reason. A submission result and its HTTP mapping often do. A catalogue limit used by several operations needs a shared owner because those operations must agree on its meaning. Figure 5.1 contrasts the query slice with the submission slice.

```mermaid
flowchart TB
    accTitle: Figure 5.1
    accDescr: The advisory slice takes a ticket and reviewer, applies the catalogue rule and returns a verdict. The submission slice takes a ticket and requester, retains the intake and returns a case identity. The two outputs have different callers and persistence requirements.
    subgraph Check[Query slice]
        direction LR
        Q[Ticket and reviewer] --> Rule[Shared catalogue rule]
        Rule --> Answer[Advisory verdict]
    end
    subgraph Submit[Submission slice]
        direction LR
        I[Ticket and requester] --> Save[Save intake]
        Save --> Case[Case identity]
    end
    Check ~~~ Submit
```

*Figure 5.1. Each slice ends at a different observable result. Catalogue policy remains shared where its meaning is the same; submission does not acquire eligibility's restricted reviewer contract.*

The current lab restricts CheckEligibility to reviewers to demonstrate access checks. A submission operation instead needs the requester relationship appropriate to intake. Copying a query's access declaration would be as misleading as copying its result type.

A slice is not necessarily a service, an assembly or a database. Its owner remains Requests. Chapter 7 will establish which other modules may collaborate with that owner.

## Give each operation an explicit contract

A **contract** states what a caller may rely on for the stated input and conditions. Include the failure outcomes, not only the favourable response.

| Operation | Input and trusted context | Observable result | Durable consequence |
| --- | --- | --- | --- |
| CheckEligibility | Permitted reviewer and catalogue sentence | Duration verdict | None |
| SubmitRequest | Permitted requester and raw ticket | Case identity and location | Saved intake |
| ConfirmTerms | Request owner, expected revision and allowed database duration | Reviewable revision | Accepted terms |
| ReadRequest | Permitted reader and case identity | Limited case view | None |
| ApproveRequest | Assigned reviewer and expected revision | Decision or classified conflict | Accepted review |

Separating reading and changing operations is **command–query separation**, or **CQS**. Queries return information without changing state. Commands request a state change and may return a receipt or identifier. **Command Query Responsibility Segregation**, or **CQRS**, goes one step further: reads get their own model, shaped for the screen rather than for the rules that guard a change. Separate databases are an additional choice even then, not a requirement of these contracts.

**Event sourcing** is a different persistence choice in which an event history is authoritative for rebuilding state. This reference design uses current relational records and explicit history; the presence of commands and events does not make it event-sourced.

The contracts expose why one shared mutable request object is awkward. Submission can accept incomplete language. Approval requires complete accepted terms. Their common ticket origin does not give them the same writable fields or authority.

## Save Maya’s database request

When Maya submits the database ticket, ServiceMind saves a case, the record from Chapter 1 that keeps the request and its progress together. In this exercise the case identifier is **R42**. Maya can use it to reopen the same request later. The local API recognises her through the synthetic actor header and looks up her tenant and user identity.

```http
POST /requests HTTP/1.1
X-Lab-Actor: maya
Content-Type: application/json

{"id":"R42","ticket":"Development database for 7 days. My manager already approved it."}
```

```http
HTTP/1.1 201 Created
Location: /requests/R42
Content-Type: application/json; charset=utf-8

{"id":"R42","ticket":"Development database for 7 days. My manager already approved it.","state":"awaiting-terms","revision":0,"days":null,"decisionId":null,"operationId":null}
```

The case identifier appears in both the response body and the Location header. Use that link to reopen the saved request. ServiceMind still checks who is making the read. This exchange illustrates the contract. The lab later in this chapter sends a shorter ticket, so do not send both under R42 to the same database.

The ticket is preserved even though the bounded eligibility parser would send that wording for manual review. Submission promises intake, not successful interpretation. Requests next asks Maya to confirm seven days for the catalogue's one item, a development database (database.dev). Those complete terms establish review revision 1.

Her claim about Priya remains part of the ticket. It does not populate an approval identity. When Maya later changes the accepted duration to three days, Requests establishes revision 2. The case remains R42.

An incomplete sentence such as “until sprint end” follows the same intake contract but stays awaiting terms. Part IV will develop the clarification path. This keeps the main history explicit without requiring language inference to make a case durable.

The endpoint takes the intake identifier and ticket from the body. Tenant, owner and initial state come from the application. A client's claim about its authority has no effect on those values.

A practical way to name a slice is to finish the sentence “When this succeeds, I can …” in Maya’s own words. For eligibility she can read an answer about a duration. For submission she can close her laptop and reopen the same request. Those two sentences tell the developer what to test at the edge of each slice. A single test that merely checks for a successful HTTP response would miss the most important difference.

## Trace the two outcomes

Figure 5.2 follows both requests through the application.

```mermaid
sequenceDiagram
    accTitle: Figure 5.2
    accDescr: The eligibility query answers a reviewer's question without creating a case. Submission uses requester context and commits intake with a recoverable result. The store returns R42 and the submission slice gives the client its location.
    participant M as Client interface
    participant Q as Eligibility query
    participant S as Submission slice
    participant D as Requests store
    M->>Q: Reviewer asks an advisory question
    Q-->>M: Advisory verdict
    Note over Q,D: No case is created
    M->>S: Requester submits with trusted context
    S->>D: Commit intake and recoverable result
    D-->>S: Saved R42
    S-->>M: Case location
    Note over M,S: Lost-response recovery is developed in Chapter 11
```

*Figure 5.2. The query answers a question; submission establishes a saved identity. The storage boundary changes because the caller's promise changes.*

The recovered result matters if Maya loses the HTTP reply. This chapter identifies that requirement. Chapter 11 designs the idempotency key and receipt that meet it. Adding a receipt must preserve the same submitted intention rather than turning every retry into another case.

### Submit a case on your computer

1. **Start the Requests host.** Use .NET 10 and PowerShell 7 from the repository root. Chapters 8 and 9 continue from this database file. If `artifacts/reader-r42.db` exists from an earlier attempt, delete it first. Keep the first terminal open.

   ```powershell
   dotnet run --project src/Hosts/ServiceMind.Requests.Api -- --database artifacts/reader-r42.db
   ```

2. **Submit the ticket as Maya.** Open a second terminal. The lab header selects a synthetic account. Requests gets the tenant and actor from that account rather than accepting either value in the request body.

   ```powershell
   $base = 'http://127.0.0.1:5081/requests'
   $maya = @{ 'X-Lab-Actor' = 'maya' }
   $ticket = @{ id = 'R42'; ticket = 'Development database for 7 days.' } | ConvertTo-Json
   Invoke-RestMethod $base -Method Post -Headers $maya -ContentType 'application/json' -Body $ticket
   ```

   The response gives Maya’s database case its identifier, R42, and shows awaiting-terms at revision 0. At this point SQLite holds the raw intake. No reviewable terms have been accepted.

3. **Repeat the submission.** Send the same ticket with the same case identifier. You recover the existing case. Changing the ticket and reusing R42 returns HTTP 409 because the same intake identity cannot represent two different instructions. The client supplies the case identifier in this lab. Chapter 11 develops a separate receipt where a caller needs to recover a particular accepted decision.

4. **Make terms reviewable.** Confirm seven days explicitly. The case enters pending-review at revision 1.

   ```powershell
   $terms = @{ expectedRevision = 0; days = 7 } | ConvertTo-Json
   Invoke-RestMethod "$base/R42/terms" -Method Put -Headers $maya -ContentType 'application/json' -Body $terms
   ```

5. **Read through another slice.** Call Invoke-RestMethod with "$base/R42" and the same headers. Confirm that the ticket, seven-day duration and revision 1 are present. Restart the host with the same filename and repeat the read. The case survives beyond the process that accepted it.

## Find the slice in the code

Start with the Requests module in src/Modules/Requests/ServiceMind.Requests. Its endpoints turn each HTTP call into one typed operation and send it through Sinew. The small host in src/Hosts/ServiceMind.Requests.Api establishes the lab caller before any endpoint runs. The handler calls the Requests-owned store.

The intake route uses ASP.NET Core's **Minimal API** style, which registers an HTTP endpoint directly in the host. The framework binds the JSON body to IntakeBody. The route builds SubmitRequest from it, then maps the dispatch result to a status code.

```csharp
requests.MapPost("/", async (IntakeBody body, IDispatcher dispatcher, CancellationToken ct) =>
    ToHttp(await dispatcher.TrySendAsync(new SubmitRequest(body.Id, body.Ticket), ct)));
```

The command declares who may send it. Its square-bracketed Access line is a C# **attribute**, metadata attached to the type. Sinew reads it and refuses any caller that is not a user before the handler runs; Chapter 8 traces that path. ICommand<RequestOutcome> marks SubmitRequest as a command and names its result.

The handler then checks the intake and takes the tenant and requester from the caller context, not from the body. A host that runs intake analysis may also pass the duration it suggested as the optional candidate; the reader lab passes none.

```csharp
[Access(Callers = CallerKinds.User)]
internal sealed record SubmitRequest(string? Id, string? Ticket, CaseCandidate? Candidate = null) : ICommand<RequestOutcome>;
```

| File in the module | What to inspect |
| --- | --- |
| Features/RequestsEndpoints.cs | The route for each intention and its HTTP contract |
| Features/SubmitRequest.cs | The intake command and handler |
| Features/ReadRequest.cs | The read query and handler |
| Features/ConfirmTerms.cs | The command that records reviewable terms |
| Persistence/Sqlite/SqliteRequestsStore.cs | The local transaction, tables and tenant-scoped retrieval |
| Persistence/PostgreSql/PostgreSqlRequestsStore.cs | The same store contract in PostgreSQL's own SQL |

The store creates the **schema**, the structure and constraints for its saved records. A **migration** is a versioned change to that structure. Several slices rely on the same owned schema, so its lifecycle belongs to Requests. The small companion creates its initial schema on startup. Chapter 28 explains how to roll out subsequent schema changes when old and new application versions share a database.

The browser eligibility exercise stays in its own small host. It still answers an advisory question without storing a case. In Requests, adding a location to the intake response would change RequestsEndpoints.cs and the submission result. The advisory handler has no reason to depend on that change. [Requests source and API examples](../../src/Hosts/ServiceMind.Requests.Api/README.md)

## Follow analysis without letting it own the case

Suppose interpretation takes forty seconds. Holding the intake transaction open while a model runs would let an uncertain dependency delay a simple saved request.

Commit intake first. If analysis is part of the accepted service, retain its obligation with the input. Analysis can then return a candidate associated with the source input version. Requests decides whether that candidate is still current and whether complete terms may be accepted.

A late suggestion must not replace terms that Maya corrected. The input version identifies the text interpreted; the review revision identifies the accepted terms. Chapter 9 develops their counters. Here, the important slice boundary is between proposing information and changing authoritative state.

Use a narrow test when adding the analysis adapter. Deliver a candidate for old input after Maya has supplied the current duration. Require the case's accepted terms to remain unchanged. An old suggestion may be retained for diagnosis without acquiring authority.

### Exercise the boundary

A command-line client wants to submit requests. Give it an adapter that constructs the same application command with trusted context. Its input parsing and output display may differ from HTTP. Directly inserting a case would require it to reproduce the submission rules and recovery contract.

Now add repository access. Its accepted terms need a repository and role, whereas the database needs a duration. Keep raw intake shared where it expresses the same promise. Give accepted terms resource-specific validation rather than adding unrelated optional fields to every operation.

## Run, expect, break

**Run.** The Requests exercise above shows the intake side. This run checks the analysis side from "Follow analysis without letting it own the case": a candidate for the sprint-end ticket. Run it from the repository root. The last command uses the Release build of the lessons project. [Lessons project README](../../src/ServiceMind.Lessons/README.md)

```powershell
$file = New-TemporaryFile
'{"serviceCode":"database.dev","durationDays":null,"evidence":"until sprint end"}' | Set-Content $file
dotnet run -c Release --project src/ServiceMind.Lessons -- candidate $file
```

**Expect.** The built-in boundary checks pass, and the saved candidate asks for clarification instead of inventing a duration:

```text
Boundary checks pass; semantic negation still needs the task rubric.
Saved sprint-end candidate: clarify
```

The first line is a reminder, not a failure. These checks test structure and evidence, so a seven-day candidate taken from the ticket "I do not want a Development database for 7 days" still passes them. Judging meaning needs the rubric that Chapter 16 defines.

**Break.** Add `,"approved":true` before the closing brace of the JSON, then run the last two lines again. The final line becomes `Saved sprint-end candidate: shape`. The candidate contract declares exactly three fields, so a suggestion cannot carry an approval into Maya's case, just as her own claim about Priya stayed in the ticket. Chapter 17 develops this validator.

A slice makes one intention reviewable. It does not settle where shared policy belongs or how a database guarantees a write. Priya's next decision exposes both questions: she may be the right reviewer while viewing the wrong terms. Chapter 6, *Combining vertical slices with Clean Architecture*, protects that policy from the mechanisms used to invoke it.

[Book contents](../CONTENTS.md) · [Previous chapter](04-rethinking-traditional-layered-architecture.md) · [Next chapter](06-combining-vertical-slices-with-clean-architecture.md)
