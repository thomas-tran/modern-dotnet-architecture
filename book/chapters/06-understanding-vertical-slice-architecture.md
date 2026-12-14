# Chapter 6. Understanding Vertical Slice Architecture

Maya closes her laptop after clicking Submit. Tomorrow she expects to find a saved request. The eligibility query from Chapter 3 cannot supply that result. It calculates an answer and remembers no case.

An engineer suggests adding an insert to EligibilityHandler. Priya often checks several possible durations before choosing one. Should every check now create a request? The screen may look similar, but asking a question and accepting a submission promise different outcomes.

A **vertical slice** groups the code for one application operation from input through behaviour to result. It keeps that operation's contract and failure paths together. The slice can contain several files and call shared rules owned by its module.

## Choose the boundary by the promise

A layer groups a kind of technical responsibility. A slice groups an intention a caller can express. The two arrangements answer different navigation questions. Inside a slice, input translation, policy and storage remain distinct responsibilities.

**Cohesion**, introduced in Chapter 2, gives us a practical test. Pieces belong together when they change for the same reason. A submission result and its HTTP mapping often do. A catalogue limit used by several operations needs a shared owner because those operations must agree on its meaning.

```mermaid
flowchart TB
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

*Figure 6.1. Each slice ends at a different observable result. Catalogue policy remains shared where its meaning is the same; submission does not acquire eligibility's restricted reviewer contract.*

The current lab restricts CheckEligibility to reviewers to demonstrate access checks. A submission operation instead needs the requester relationship appropriate to intake. Copying a query's access attribute would be as misleading as copying its result type.

A slice is not necessarily a service, an assembly or a database. Its owner remains Requests. Chapter 8 will establish which other modules may collaborate with that owner.

## Give each operation an explicit contract

A **contract** states what a caller may rely on for the stated input and conditions. Include the failure outcomes, not only the favourable response.

| Operation | Input and trusted context | Observable result | Durable consequence |
| --- | --- | --- | --- |
| CheckEligibility | Permitted reviewer and catalogue sentence | Duration verdict | None |
| SubmitRequest | Permitted requester and raw ticket | Case identity and location | Saved intake |
| AcceptTerms | Permitted actor, current input and complete resource parameters | Reviewable revision | Accepted terms |
| GetRequest | Permitted reader and case identity | Limited case view | None |
| ApproveRequest | Assigned reviewer and expected revision | Decision or classified conflict | Accepted review |

Separating reading and changing operations is a modest application of **Command Query Responsibility Segregation**, or **CQRS**. Queries return information. Commands request a state change and may return a receipt or identifier. Separate databases are an additional choice, not a requirement of these contracts.

**Event sourcing** is a different persistence choice in which an event history is authoritative for rebuilding state. This reference design uses current relational records and explicit history; the presence of commands and events does not make it event-sourced.

The contracts expose why one shared mutable request object is awkward. Submission can accept incomplete language. Approval requires complete accepted terms. Their common ticket origin does not give them the same writable fields or authority.

## Establish R42 without inventing approval

The next exchange is a design for durable submission. It is not a new endpoint in the eligibility lab. The authenticated adapter supplies tenant and requester.

```http
POST /requests HTTP/1.1
Content-Type: application/json

{"ticket":"Development database for 7 days. My manager already approved it."}
```

```http
HTTP/1.1 201 Created
Location: /requests/R42
Content-Type: application/json

{"requestId":"R42","state":"awaiting-terms","reviewRevision":null}
```

R42 is a short teaching label, not a prescribed identifier format. The sample DTOs may use Guid while the diagrams and contracts abbreviate it for readability. Treat identifiers as opaque references; their numbers do not establish order or permission.

The ticket is preserved even though the bounded eligibility parser would send that wording for manual review. Submission promises intake, not successful interpretation. Requests next asks Maya to confirm the catalogue item database.dev and seven days. Those complete terms establish review revision 1.

Her claim about Priya remains part of the ticket. It does not populate an approval identity. When Maya later changes the accepted duration to three days, Requests establishes revision 2. The case remains R42.

An incomplete sentence such as “until sprint end” follows the same intake contract but stays awaiting terms. Part IV will develop the clarification path. This keeps the main history explicit without requiring language inference to make a case durable.

For the proposed write contract, reject unknown fields that attempt to supply tenant, owner or approved status. Other APIs can choose a different field-evolution policy, but they still must prevent client input from assigning authority.

A practical way to name a slice is to finish the sentence “When this succeeds, I can …” in Maya’s own words. For eligibility she can read an answer about a duration. For submission she can close her laptop and reopen the same request. Those two sentences tell the developer what to test at the edge of each slice. A single test that merely checks for a successful HTTP response would miss the most important difference.

## Trace the two outcomes

```mermaid
sequenceDiagram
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
    Note over M,S: Lost-response recovery is developed in Chapter 13
```

*Figure 6.2. The query answers a question; submission establishes a saved identity. The storage boundary changes because the caller's promise changes.*

The recovered result matters if Maya loses the HTTP reply. This chapter identifies that requirement. Chapter 13 owns the full retry-key and receipt design. Adding a receipt must preserve the same submitted intention rather than turning every retry into another case.

### Walk the submission design

1. **Write the acceptance boundary.** Define raw ticket limits and the trusted requester context. Keep term interpretation separate.
2. **Create the owned records.** Save the case and the information needed to recover its accepted submission together.
3. **Return the saved identity.** Send R42 and its location after commitment. A favourable eligibility verdict is not a substitute.
4. **Confirm the complete terms.** Establish database.dev and seven days as revision 1 through a distinct permitted operation.
5. **Read through the published query.** Maya can find the case later without knowing its table structure.
6. **Change one requirement.** Add a case-location field to submission's result. CheckEligibility should not gain a storage dependency.

Inspect the actual records when implementing this design. A success response without a surviving case violates submission's promise. Several identical query answers without saved cases are correct.

## Put the files where the change can be followed

The current project has one feature.

```text
src/ServiceMind.Eligibility/
    Program.cs                      endpoint and host composition
    LabCaller.cs                    synthetic caller adapter
    Features/CheckEligibility.cs    query, access and handler
    Core/RequestPolicy.cs           shared catalogue calculation
    LabPage.cs                      browser form
```

A short endpoint can stay in Program.cs at this size. As operations grow, move their translation and results next to their handlers. Leave module registration in the host.

The proposed durable layout makes the next operations visible.

```text
Requests/
    Features/
        SubmitRequest/
        GetRequest/
        AcceptTerms/
        ApproveRequest/
    Domain/
        CataloguePolicy.cs
        ApprovalPolicy.cs
    Persistence/
        schema, migrations and transaction adapters
```

A **schema** defines storage structure and constraints. A **migration** changes that structure in a versioned way. Several slices rely on the same owned schema, so its lifecycle belongs to Requests rather than an arbitrary feature folder.

The layout does not grant every slice unrestricted writes. AcceptTerms and ApproveRequest must preserve the same lifecycle. A query can use a direct permitted projection; a decision involving competing writers needs stronger persistence semantics. Chapter 7 explains where an application-owned contract protects that difference.

## Follow analysis without letting it own the case

Suppose interpretation takes forty seconds. Holding the intake transaction open while a model runs would let an uncertain dependency delay a simple saved request.

Commit intake first. If analysis is part of the accepted service, retain its obligation with the input. Analysis can then return a candidate associated with the source input version. Requests decides whether that candidate is still current and whether complete terms may be accepted.

A late suggestion must not replace terms that Maya corrected. The input version identifies the text interpreted; the review revision identifies the accepted terms. Chapter 10 develops their counters. Here, the important slice boundary is between proposing information and changing authoritative state.

Use a narrow test when adding the analysis adapter. Deliver a candidate for old input after Maya has supplied the current duration. Require the case's accepted terms to remain unchanged. An old suggestion may be retained for diagnosis without acquiring authority.

### Exercise the boundary

A command-line client wants to submit requests. Give it an adapter that constructs the same application command with trusted context. Its input parsing and output display may differ from HTTP. Directly inserting a case would require it to reproduce the submission rules and recovery contract.

Now add repository access. Its accepted terms need a repository and role, whereas the database needs a duration. Keep raw intake shared where it expresses the same promise. Give accepted terms resource-specific validation rather than adding unrelated optional fields to every operation.

A slice makes one intention reviewable. It does not settle where shared policy belongs or how a database guarantees a write. Priya's next decision exposes both questions: she may be the right reviewer while viewing the wrong terms. Chapter 7 protects that policy from the mechanisms used to invoke it.

[Book contents](../CONTENTS.md) · [Previous chapter](05-rethinking-traditional-layered-architecture.md) · [Next chapter](07-combining-vertical-slices-with-clean-architecture.md)
