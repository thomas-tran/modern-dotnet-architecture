# Reading and verifying the chapter exercises

Read the chapters in sequence. Each uses the same employee request and adds a guarantee that the preceding operation could not provide.

| Chapter | Design question | Evidence available to the reviewer |
| --- | --- | --- |
| [6 · Understanding Vertical Slice Architecture](chapters/06-understanding-vertical-slice-architecture.md) | Which changes belong to one feature, and which business rule needs a single owner? | Figures 6.1–6.2 contrast the advisory query with the proposed durable submission. The running eligibility endpoint distinguishes actor denial, invalid input and a negative business verdict. |
| [7 · Combining vertical slices with Clean Architecture](chapters/07-combining-vertical-slices-with-clean-architecture.md) | Who can approve this revision, and how long does that answer remain valid? | Figure 7.1 shows source dependencies. Figure 7.2 follows an interleaved edit. The standalone policy table exercises the seven decisions. Chapter 10 supplies the conditional SQL and relational experiment. |
| [14 · Reliable messaging with the transactional outbox](chapters/14-reliable-messaging-with-the-transactional-outbox.md) | What must commit with approval? | The file-backed producer lesson tests the case, decision, receipt and two outgoing payloads. Figures 14.1–14.2 locate the transaction and the relay's repeat window. |
| [15 · Idempotency, inboxes and duplicate delivery](chapters/15-idempotency-inboxes-and-duplicate-delivery.md) | What can the receiver establish after a lost acknowledgement? | The consumer lesson shares the .NET SQL helper and reads its saved file. It tests rollback, duplicate delivery, subscriber independence, equivalent operation reuse and conflicting payloads. |

## Reproduce the executable evidence

Use a Windows x64 checkout, the .NET 10 SDK, PowerShell 7 and the Windows Native AOT build tools. Run from the repository root. The first two commands create separate self-contained builds. The final command compares printed lesson source with the project and compiles the standalone listings directly from Markdown. An unmatched edit fails verification. [Local lab and compiler prerequisites](../guide/01-onboarding-eligibility.md)

```powershell
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot
& ./scripts/Test-Companion.ps1 -Binary artifacts/jit/ServiceMind.Eligibility.exe,artifacts/aot/ServiceMind.Eligibility.exe
```

1. **Compare the two HTTP paths.** Each executable serves its home page and passes ten HTTP cases. The runner compares the decision bodies. A mismatch establishes a contract difference on the tested platform.
2. **Check the policy decisions.** Expect one allowed review, four hidden cases and two refresh results. The program exits with an error if any verdict differs. The chapter explains how the actual write must still protect against an edit after policy evaluation.
3. **Recover the producer work.** Run ProducerLesson.cs through the .NET console project with a fresh file in the runner's temporary directory. The interrupted call leaves a pending case and no dependent records. A successful call and its repeat leave one D4 and two messages.
4. **Extend the saved file.** Run ConsumerLesson.cs through the same console project. It reads M9 and E9 from that same file and verifies receiver rollback, retained effects and term conflicts.
5. **Break the guarantees.** The runner removes consumer identity from the inbox key and requires Timeline's independent handling to fail. It also inserts an early producer commit and requires the rollback assertions to catch the resulting partial decision.

The HTTP processes stop after checks. The C# lesson and connected .NET SQLite lessons use a disposable temporary directory. Published binaries live under the ignored artifacts directory. To follow the two printed lessons manually, retain the same chosen database file between the producer and consumer commands.


## Technical review questions

- When Maya edits a ticket, which change invalidates the previous model suggestion, and which change requires a new human review? Trace both versions from Chapter 6 to the domain model.
- Which fact in Chapter 7 can change after a pure function has returned Allow? Point to the mechanism that serialises that change and identify the test that requires independent database connections.
- Pause Timeline at the marked point in the Chapter 15 consumer exercise. Which two records let an operator distinguish an approved request from a provisioned database? Explain what a relay restart can repeat and what an inbox can deduplicate.
- Apply the same three decisions to purchase approval. Identify one invariant you would change for a price reduction and one additional failure case introduced by reserving funds.

The [reference architecture](REFERENCE-ARCHITECTURE.md) supplies the cross-chapter answers. The [roadmap](../ROADMAP.md) identifies subsequent PostgreSQL concurrency, transport recovery, cloud and independent technical-review milestones.

## Extend the review through Part II

The [Part II contents](CONTENTS.md) now link Chapters 5–10. Chapter 9 supplies the generated-source build walkthrough. Chapter 10 includes an additional runnable lesson using two SQLite connections and competing workers. The PowerShell Test-Companion.ps1 command checks printed source against the .NET project, verifies stale-revision rejection, atomic rollback and one committed decision, then selects a missing-revision variant and requires the stale-review check to fail. This relational experiment is the starting acceptance model for the later PostgreSQL adapter.

## Executable lessons in the remaining parts

The PowerShell command also checks and runs the C# lessons from Chapters 12, 20, 21, 22, 25, 26 and 35. They verify additive contract reading, output-shape checks with a deliberate semantic limitation, task accounting, disclosure digest integrity and illustrative backlog arithmetic. These .NET mechanism lessons do not contact a model, wallet, provider or cloud service. Chapter 26 also contains the separate .NET protocol lesson described below. Chapter 28's dependency recipe has configuration and isolated boot/restart evidence. The durable ServiceMind hosts still need the integration runs identified in the roadmap.

## Connected AI chapter lessons

Chapter 19 now requests the complete candidate shape and supplies an authored saved-response fixture. The runner feeds that exact fixture into Chapter 20's file input and requires clarification. Chapter 20 also rejects non-object and duplicate-member input while preserving explicit semantic counterexamples.

Chapter 21 demonstrates that a permitted passage can still contain a hostile instruction. Chapter 22 exercises original task identities, owner-versioned outcomes, scoped recorded tool choices, denied operations and a finite run budget. The recorded selections stand in for a model. The lesson makes no live-agent or persistent-workflow claim.

The runner also compiles Chapter 23's plain C# delegated-read policy and checks one permitted and eight denied cases. This verifies decisions over synthetic trusted facts. A real authentication and grant adapter still requires application-entry tests.

## Digital-trust and operating chapter revision

Chapters 24–40 now follow identity provenance, Daniel's minimal training assertion, proof verification, expiry, local environment, Azure mapping, compatible release, diagnosis, restore, measurement and architectural change. The closing procurement and shared-access cases introduce new decisions rather than retelling approval.

The runner extracts Chapter 26's actual C# issuer/holder/verifier listing and uses the companion's public-only NuGet.Config in the temporary exercise directory. SdJwt.Net 1.0.10 verifies a key-bound presentation with the score absent. Wrong expected challenge, wrong proof audience and an altered disclosure are rejected. The explicit reflection property qualifies the printed JIT exercise only. The separate SQLite lesson checks account context, expiry, rollback, replay and review revision after a successful protocol boundary.

The [Azure foundation](../infra/azure/README.md) includes the same Bicep printed in Chapter 30 and an inactive manual OIDC preview workflow. Bicep 0.43.8 compiled the messaging and scoped-role template locally. No Azure deployment, data-plane identity test or cloud recovery run is claimed.

Chapters 33–36 distinguish an illustrative matched-work comparison, recorded eligibility startup samples and unexecuted workflow/scaling experiments. Chapters 37–40 specify projection migration, execution-owner transfer, procurement prerequisites and attributable cancellation. Those design walkthroughs require their stated integration acceptance tests before being treated as deployed behaviour.
