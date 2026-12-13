# Reading and verifying the three exemplary chapters

Read the chapters in sequence. Each uses the same employee request and adds a guarantee that the preceding operation could not provide.

| Chapter | Design question | Evidence available to the reviewer |
| --- | --- | --- |
| [6 · Understanding Vertical Slice Architecture](chapters/06-understanding-vertical-slice-architecture.md) | Which changes belong to one feature, and which business rule needs a single owner? | Figures 6.1–6.4 trace the feature, the live query and the proposed durable write. The running eligibility endpoint distinguishes actor denial, invalid input and a negative business verdict. |
| [7 · Combining vertical slices with Clean Architecture](chapters/07-combining-vertical-slices-with-clean-architecture.md) | Who can approve this revision, and how long does that answer remain valid? | Figure 7.1 shows source dependencies. Figure 7.2 follows an interleaved edit. The standalone policy table exercises the seven decisions. The PostgreSQL conditional write specifies the guard for the later persistence lab. |
| [14 · Reliable messaging with the transactional outbox](chapters/14-reliable-messaging-with-the-transactional-outbox.md) | Which work survives approval, and can one subscriber fall behind without blocking the others? | Figures 14.1–14.2 show distinct queues and commit points. The SQLite lesson reproduces a rollback and two independent subscriptions. The final drill specifies the future RabbitMQ experiment. |

## Reproduce the executable evidence

Use a Windows x64 checkout, the .NET 10 SDK, Python 3 with sqlite3 and the Windows Native AOT build tools. Run from the repository root. The first two commands create separate self-contained builds. The final command reads the executable lessons directly from their Markdown so an edit to a listing changes what gets tested. [Local lab and compiler prerequisites](../guide/01-onboarding-eligibility.md)

```powershell
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot
python tests/exemplars.py artifacts/jit/ServiceMind.Eligibility.exe artifacts/aot/ServiceMind.Eligibility.exe
```

1. **Compare the two HTTP paths.** Each executable serves its home page and passes ten HTTP cases. The runner compares the decision bodies. A mismatch establishes a contract difference on the tested platform.
2. **Check the policy decisions.** Expect one allowed review, four hidden cases and two refresh results. The program exits with an error if any verdict differs. The chapter explains how the actual write must still protect against an edit after policy evaluation.
3. **Recover the missing work.** The SQLite program first confirms the interrupted transaction left both tables empty. It then accepts the command and the event, holds back Timeline, and shows one committed effect in each of three consumers after replay.
4. **Break the inbox key.** The runner executes the chapter’s suggested mutation in a separate process. With uniqueness on the message alone, Notifications uses the row that Timeline needs. The final count assertion fails as predicted. The unmodified chapter stays on disk.

The two HTTP processes stop after the checks. The C# lesson uses a temporary directory and the Python lesson uses an in-memory database. Published binaries live under the ignored artifacts directory.

## Technical review questions

- When Maya edits a ticket, which change invalidates the previous model suggestion, and which change requires a new human review? Trace both versions from Chapter 6 to the domain model.
- Which fact in Chapter 7 can change after a pure function has returned Allow? Point to the mechanism that serialises that change and identify the test that requires independent database connections.
- Stop Timeline in Figure 14.1. Which two records let an operator distinguish an approved request from a provisioned database? Explain what a relay restart can repeat and what an inbox can deduplicate.
- Apply the same three decisions to purchase approval. Identify one invariant you would change for a price reduction and one additional failure case introduced by reserving funds.

The [reference architecture](REFERENCE-ARCHITECTURE.md) supplies the cross-chapter answers. The [roadmap](../ROADMAP.md) identifies subsequent PostgreSQL concurrency, transport recovery, cloud and independent technical-review milestones.

## Extend the review through Part II

The [Part II contents](CONTENTS.md) now link Chapters 5–10. Chapter 9 supplies the generated-source build walkthrough. Chapter 10 includes an additional runnable lesson using two SQLite connections and competing workers. The existing tests/exemplars.py command extracts it directly from the manuscript, verifies stale-revision rejection, atomic rollback and one committed decision, then removes the revision guard and expects the stale-review assertion to fail. This relational experiment is the starting acceptance model for the later PostgreSQL adapter.

## Executable lessons in the remaining parts

The tests/exemplars.py command also reads and runs the Python listings from Chapters 12, 20, 22, 25 and 35. They verify additive contract reading, output-shape checks with a deliberate semantic limitation, task accounting, disclosure digest integrity and illustrative backlog arithmetic. These focused lessons do not contact a model, wallet, provider or cloud service. Chapter 28's Compose listing has configuration validation evidence; its infrastructure and the durable ServiceMind hosts still need the integration runs identified in the roadmap.
