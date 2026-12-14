# Publication plan

## Revision brief

Deliver the [proposal](PROPOSAL.md) through one continuing ServiceMind journey. The reader can read basic C# and HTTP. Introduce architectural concepts before relying on them and supply each lab's tools, working directory, input and expected observations.

The [chapter journey review](CHAPTER-JOURNEY-REVIEW.md) supplies all forty chapter outcomes. The [second developmental review](SECOND-DEVELOPMENTAL-REVIEW.md) prioritises implementation depth. These are editorial documents, excluded from the standalone edition.

## A chapter's work

| Move | What the author supplies | Review question |
| --- | --- | --- |
| Establish the changed condition | An earlier result and a concrete new difficulty. | Why is this chapter needed now? |
| Introduce the concept | Plain definition, relevant vocabulary and one small example. | Can the reader explain it without repeating a pattern name? |
| Explain the mechanism | Trace participants, inputs, records and ordering through a purposeful figure. | What causes the observed outcome? |
| Make the decision | A credible simpler alternative, the chosen constraints and consequences. | Under what conditions would the alternative win? |
| Implement progressively | Dependency-ordered steps, manageable listings and explanation of significant lines. | Can the reader locate where each guarantee is enforced? |
| Verify and interpret | Expected output, one deliberate failure and the explanation of a wrong result. | Does the evidence answer the opening problem? |
| Continue the journey | A concrete result and an unresolved boundary. | What will the next chapter use? |

These are teaching moves, not mandatory repeated headings. A design-decision chapter produces an inspected decision record. A construction chapter produces a running change. An incident chapter lets readers inspect records before revealing the diagnosis.

An unfamiliar term may appear early with the definition needed there. Its primary chapter later develops the mechanism. Do not send readers forward to learn what they need to understand the current example.

## Maintain one history

Use the canonical history in the proposal and [reference architecture](REFERENCE-ARCHITECTURE.md). Introduce identifiers with their meanings. Before an alternate outcome, identify the exact point where its history diverges.

The main case is R42. Seven-day review revision 1 becomes three-day review revision 2. D4 approves that revision, M9 directs O7 and E9 reports the decision. Ref7 is the resulting allocation. K7 releases Ref7 after cancellation. O8 is a separately authorised replacement.

The broader onboarding request is visible from the opening story. Accepted plan P12 is a separately versioned object developed in Part IV. It can reference R42 subject to current reuse policy. Daniel remains R84. A model's source-input version, reviewed terms and operational progress must not share an unexplained revision number.

## Consolidate teaching responsibility

| Chapters | Teaching responsibility |
| --- | --- |
| 3, 6, 9, 34 | Run the browser contract once, organise distinct operations, assemble the Sinew path, then publish and qualify two runtimes. |
| 7, 10 | Express the policy and storage promise, then implement and test concurrency. Print the conditional SQL in 10. |
| 8, 11, 14 | Assign writers, classify directed work and facts, then implement producer commitment. |
| 13–17 | Browser receipt, producer transaction, receiver effect, projection recovery and external cleanup. Each investigates a different uncertainty. |
| 18–23 | Label and score, obtain a response, validate it, retrieve scoped context, account for a plan and govern a delegated tool. |
| 24–27 | Establish identity facts, teach disclosure, verify and accept a presentation, then enforce time-bounded evidence. |
| 28–32 | Start local dependencies, map hosts and identity, deploy compatible versions, diagnose an incident and recover retained work. |
| 33–36 | Match timed work, qualify builds, measure equivalent responses and locate the actual capacity limit. |
| 37–40 | Revisit an earlier decision, transfer outstanding ownership, challenge the model in procurement and decide a new access case. |

## Executable lessons and the application

Label the activity before its first instruction.

- A companion lab exercises implemented .NET behaviour through the stated entry path.
- A standalone mechanism lesson tests a narrow property using a small model.
- A design walkthrough follows stated records and expected outcomes for an integration not yet implemented.

Prefer actual handoffs between lessons. The producer model writes a disposable file. The receiver reads that file and extends it. Save fixtures for inference so a reader without a model can still follow validation. Explain the mapping from simplified tables to the target .NET adapter and identify any omitted authority, tenancy or transport behaviour.

Do not claim the continuous application exists because isolated scripts pass. The [roadmap](../ROADMAP.md) records separate milestones for persistent lifecycle, durable transport, provider simulation, model evaluation, agent tools, actual .NET credential verification and Azure deployment.

## First revision batch

1. **Correct the starting history.** Align the introduction, submission design and identifier introductions. Move repeated concurrency implementation to 10 and runtime publishing to 34.
2. **Revise Chapters 13–17.** Follow one approval through receipt recovery, saved messages, repeated consumption, delayed views and targeted release. Give producer and consumer lessons a shared file and test their saved state.
3. **Follow references.** Update the exercise guide, capstone pointers and packaging where material moves. Preserve exact chapter titles and number figures in reading order.
4. **Prove the revision.** Run the changed lessons including deliberate mutations, check chapter order and local links, then rebuild and inspect the reader formats.
5. **Record the result.** State which chapters were revised, what was tested and which application milestones remain open.

## The wider product scenario

Use the [ServiceMind use case](SERVICEMIND-USE-CASE.md) and [pinned Sinew feature map](SINEW-FEATURE-COVERAGE.md) when selecting implementation increments. The story begins with the full business need and builds the database operation first. Human waits belong to persisted application state. Do not imply an implemented general workflow-engine integration in the pinned Sinew version. Keep transport, saga, stream and batch qualification explicit.

## Subsequent batches

| Batch | Manuscript and companion work | Completion evidence |
| --- | --- | --- |
| Feature-to-workflow | Consolidate Part II around a persisted .NET submission, approval and cancellation path. Implement PostgreSQL and RabbitMQ integration with a provider simulator. | Application-entry tests, stale-review rejection, rollback, subscriber isolation and reconciliation of late effects. |
| AI and agent | Connect Chapters 18–23 using one dataset, candidate contract, saved responses and separate P12. | Measured model comparison, clarification path, accepted plan, working status tool and denied or revoked access. |
| Digital trust | Connect Chapters 24–27 to a pinned .NET issuer/holder/verifier. | Selected disclosure, invalid proof rejection, account association, atomic challenge consumption and expiry histories. |
| Deployment and operations | Provide explained Bicep and pipeline files, then carry one revision through an incident and restore. | Sandbox identity checks, compatibility observation, retained operation recovery and teardown inventory. |
| Measurement and evolution | Complete one equivalent-work comparison and workflow experiment. Revise the closing cases from their evidence. | Reproducible raw results, bounded claims, cutover with unresolved operations and a worked final decision. |

## Architecture views

Follow the [diagram policy](../publishing/DIAGRAMS.md). Introduce context in 1 and responsibility in 4 before detailed code and message traces. Keep local process boundaries in 28 and Azure hosts and identities in 29. Archify supplies the explorable overview and selected deployment maps. Mermaid remains the sequence and state source. Qualify static SVGs at print and EPUB sizes before replacing existing figures.

## Review and publication

Read each revised batch continuously before copy-editing. Ask whether every chapter introduces a distinct problem, whether each new concept is explained when needed and whether the next activity uses an earlier result. Consolidate related sections and retain useful depth.

Check figures for semantic accuracy as well as rendering. A release diagram must expose compatibility. A benchmark diagram must expose the timed boundary. A task graph must show prerequisites. Describe figures so the argument remains intelligible without colour.

Run printed code and commands with recorded versions. Check expected negative outcomes and retained records. Rebuild HTML, tagged PDF and EPUB, verify navigation and inspect representative code and diagrams. [Publication build guide](../publishing/README.md)

An independent technical reader should execute the core journey and explain why each record exists. An editorial reader should challenge a choice and follow the worked response. Complete the resulting fixes before making a publication-ready claim. Rights, final edition metadata and release timing remain publication decisions.

## Revision evidence and remaining construction

Chapters 24–40 now carry the results of the earlier journey into trust, operations, performance and evolution. The digital-trust batch adds a pinned SdJwt.Net issuer/holder/verifier exercise. The deployment batch adds explained Bicep source for messaging and identities and an inactive manual preview workflow. The closing chapters solve projection migration, execution-owner cutover, procurement and shared-access cancellation as distinct cases.

The executed protocol lesson and compiled infrastructure narrow two gaps from the developmental review. They do not complete authenticated account association, durable evidence acceptance or full Azure provisioning. Continue the application milestones in the roadmap, then revise the design walkthroughs against their integration evidence. Preserve the proposal's chapter names and teaching responsibilities.


## Whole-book editorial and visual pass

The [whole-book review](WHOLE-BOOK-REVIEW.md) records all forty chapter dispositions, primary teaching homes and release gates. Chapters 3–11 have been consolidated around distinct reader outcomes. The AI intake branch explicitly rejoins the main history, and P12 cancellation respects current case ownership and other active uses. Six new explanatory figures cover versions, retries, delegated permission, expiry, restore and cleanup ownership; three redundant early figures are removed.

The continuous application, live-model evaluation, authenticated evidence association and full cloud integration remain separate implementation gates. The revised edition passed its printed lessons and structure checks. Its HTML, tagged PDF and EPUB contain forty chapters and eighty-five figures, with nineteen selected figure pages inspected and EPUBCheck reporting no errors or warnings. Independent reader review remains a release gate.


## Reader language direction

Use C#/.NET for executable application and mechanism lessons, and PowerShell 7 for setup, HTTP checks and operational automation. Follow the [.NET example migration](DOTNET-EXAMPLES-PLAN.md) before revising the printed listings. Python remains an authoring-tool dependency only. Preserve behaviour and measured provenance while removing the reader language detour.
