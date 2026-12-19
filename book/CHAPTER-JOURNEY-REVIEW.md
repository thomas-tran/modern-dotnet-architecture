# How the reader builds ServiceMind

> This review uses the forty-chapter numbering that preceded the December 2026 restructure to thirty-eight chapters. Its links point to the renamed chapter files.

Developmental review of *Architecting Modern .NET Applications* · 14 December 2026 · manuscript 1c06f59

## Recommendation

Keep the eight parts and forty chapter titles for the next revision. Change what counts as progress. Each chapter should leave the reader with a decision they can defend, a working change they can inspect or a failure they can now explain. The next chapter should put that result under pressure.

The [proposal](PROPOSAL.md) already distinguishes the topics well. Its weakness is that a topic can be covered thoroughly while the reader makes no progress on the application. A reader can finish three tours of the eligibility endpoint and still have no idea how to turn the first approved request into reliable work. Require a concrete result and its next use in the proposal for every chapter. The map below supplies both.

The best existing example is [Chapter 34](chapters/32-source-generation-sinew-and-native-aot.md) into [Chapter 35](chapters/33-measuring-application-and-workflow-performance.md). The first chapter produces two builds and checks that they give the same answers. The next starts with those very binaries and measures time to a first useful answer. Skipping the earlier work would make the comparison difficult to defend. Aim for that relationship throughout the book.

## What to borrow from Xiao Ma

I reviewed the contents, preface, four part openings and selected chapters of Xiao Ma’s *Multi-Agent AI Engineering*. Page numbers here refer to the supplied PDF, counting its cover as page 1.

| Where to look | What the reference accomplishes | How to adapt it |
| --- | --- | --- |
| Preface and part openings, pp. 34–37, 44, 154, 444 and 720 | The reader can see how foundations lead to construction, operation and independent judgement. Each part explains the new difficulty. | Open each ServiceMind part with a short incident and the question the reader is now equipped to tackle. Keep the chapter list in the contents. |
| Chapters 2–4, pp. 93–95, 98–112, 114 and 130–151 | Principles become commitments for the running assistant. A contract precedes construction. Early tests give the reader a basis for evaluating the framework implementation. | Carry one eligibility contract from the browser into the slice. Test the rule directly, then show exactly which checks Sinew adds when the same request goes through the application. |
| Chapters 4–6, pp. 151, 156, 170–180 and 225–226 | An interaction that worked under earlier assumptions becomes the next engineering problem. The author assembles a working handoff, tests it and gives readers criteria for choosing a collaboration pattern. | Follow the same saved decision into a delivery failure. Once the sender can recover, lose the receiver’s acknowledgement. Require the reader to locate the remaining risk before introducing the next mechanism. |
| Chapters 11–13, pp. 444–446, 508–512 and 580–584 | Evaluation, diagnosis and improvement form a feedback loop. | Take a misinterpreted ticket from the AI evaluation, retain a safe diagnostic record and use it to decide whether to change the parser, model or user interface. |
| Chapters 16 and 18, pp. 722–723, 758–761 and 796–798 | Cases test whether earlier ideas transfer. The final review changes the authority requested of the system. | Let procurement challenge the compensation policy. End ServiceMind with a contested decision about access that readers must resolve using earlier evidence. |

The useful resemblance is in the progression. A chapter that diagnoses a design failure needs a different shape from one that builds and runs code. Preserve those differences. An extra agent, framework comparison or chapter summary should earn its space by changing a reader’s decision.

## Fix continuity before polishing prose

### Give Maya a single history

The introduction presents a successful approval for a seven-day request before Chapter 1 introduces a change. [Chapter 6](chapters/05-understanding-vertical-slice-architecture.md) creates R42 from a ticket whose duration is unknown. [Chapter 10](chapters/09-modelling-business-rules-approvals-and-concurrency.md) opens with a seven-day revision. The missing transition forces the reader to guess when the first reviewable terms appeared. [Chapter 22](chapters/20-building-an-event-driven-ai-onboarding-agent.md) calls all five tasks Maya’s original ticket, and [Chapter 40](chapters/38-architectural-lessons-and-future-evolution.md) introduces repository access as if it were new.

Use the following history consistently in prose, payloads, captions and exercises.

1. Maya asks for seven days. Her note about a conversation with Priya remains part of the ticket. The introduction can stop at Priya’s question about what she is being asked to approve.
2. Requests saves R42. Show Maya confirming the catalogue item and seven days, establishing review revision 1. Save the sprint-end wording for a separate text interpretation exercise in Part IV.
3. Maya changes the duration to three days. Priya’s old screen refers to revision 1. Her first attempt fails. She reopens the case and approves revision 2. That decision is D4.
4. Requests owes one allocation instruction, M9, for operation O7. It also publishes the approval fact E9. Introduce each short identifier alongside its meaning when it first appears. Chapter 11 currently uses M9 and E9 together before explicitly pairing them with their message names.
5. The ordinary outcome is an accepted resource Ref7. To investigate a different outcome, begin with a precise branch point such as “Return to the moment after the provider took O7. This time Maya cancels before its reply arrives.” Keep replacement O8 separate.
6. Give the wider onboarding plan its own identity. Its database task can refer to R42 and check that the existing allocation satisfies the task. Explain the check that prevents a second allocation. A new plan approval must specify which additional tasks it covers. Keep Daniel’s contractor case R84 separate.
7. Close the book by deciding which access can safely be removed when a plan is cancelled. Repository membership already exists in Chapter 22. The new difficulty is proving who granted it and whether anyone else still requires it.

### Give each explanation one home

Across the forty manuscripts I counted 521 second-level headings and 26 third-level headings. Thirty-two chapters have at least twelve peer sections. [Chapter 9](chapters/08-building-the-first-complete-feature-with-sinew.md) has nineteen. Small sections on the same subject frequently sit several pages apart. Readers lose the distinction between the main argument and a variation on it.

The following recommendations come from comparing listings, walkthroughs and diagrams. Three code blocks match exactly across chapters after trimming surrounding whitespace.

| Manuscript evidence | Editorial action |
| --- | --- |
| Chapters 3, 6 and 9 repeat the actor and duration experiment. Chapters 6 and 9 print the identical C# query and handler. | Run the browser matrix once in Chapter 3. In Chapter 6 sketch the two feature contracts and their folder boundaries. Print and build the C# implementation in Chapter 9. Pair a passing rule test with an access test that fails if the dispatcher's checks are bypassed. |
| Chapters 7 and 10 both use the 09:02–09:04 race and the identical PostgreSQL update. Figure 7.2 has the edit land during the handler. The prose places it before the click. | End Chapter 7 with the policy result and the operation the storage adapter must guarantee. In Chapter 10 distinguish two schedules, an edit before the click and an edit between read and write. Show why the second defeats a check made only at handler entry. Print the SQL once. |
| Chapters 9 and 34 repeat the same publishing and parity commands. Chapter 3 mentions Native AOT before the reader needs it. | Keep the ordinary development run in Chapter 9. Introduce advance compilation, platform prerequisites and the two publish commands together in Chapter 34. |
| Chapters 8, 11 and 14 all teach who consumes the approval fact. Figures 11.1 and 14.1 both show queue fan-out. | Chapter 8 names who may write each record. Chapter 11 follows the work and facts between owners. Chapter 14 shows exactly where the transaction ends and what the relay can read after restart. Draw queue topology once. |
| Chapter 14 already demonstrates the receiver’s inbox and a paused Timeline. Chapters 15 and 16 revisit both. | Keep the producer rollback in 14. Extend that listing with the inbox and duplicate-delivery mutation in 15. Use an out-of-order cancellation and a missing subscription to distinguish two recovery procedures in 16. Update the example runner and cross-references when moving code. |
| Chapter 17 introduces all five tasks and partial completion before Chapter 22. Chapter 22 describes dependencies late, after the figure and accounting exercise. | Close 17 with the single cleanup operation. In 22 introduce prerequisite relationships before drawing them. Replace the five parallel arrows in Figure 22.1 with a graph that distinguishes training assignment from evidence of completion and shows exactly which work waits. |
| Chapter 19’s connectivity example returns only an integer duration. Chapter 20’s validator requires three fields and permits a missing duration. | Keep the small probe. Add one full response at the end of 19 that can pass unchanged into 20. Include a saved synthetic response so readers without a model can take the same next step. |
| Chapter 23 mentions SD-JWT packages before explaining selective disclosure. Chapter 24 defines a claim twice. Chapter 25 has two separate discussions of library scope. | Explain identity and authority briefly where they first affect the caller. Keep Chapter 23 about a delegated read, consolidate the claim definition in 24 and teach the library boundary once at the transition from 25 to 26. |
| Chapter 28 explains only after an eight-step procedure that the supplied containers cover steps 1–3. | Give the runnable container checks their own procedure. Start a separate design exercise for migrations, application hosts and the end-to-end workflow. Tell readers what they can complete before they open a terminal. |
| Chapter 40 reconstructs Maya and Daniel, revisits both in exercises and offers two conceptual summaries. | Keep a compact case record. Spend the rest of the chapter deciding a new case with incomplete evidence. Supply a worked answer and the conditions that would change it. |

## A chapter the reader can follow

Organise a substantial chapter around a few questions. Use headings specific to the incident. Several of these moves can share a section.

1. **What changed?** Show the result the reader already has. Change one condition that makes it inadequate.
2. **Why did it fail?** Let the reader predict the outcome. Introduce the new concept in ordinary language and trace the mechanism through one diagram.
3. **What should we choose?** Compare the simplest credible alternative with the proposed design under the same conditions. Explain when the simpler option wins.
4. **How do we make the change?** Work through the implementation in dependency order. For each consequential step give the input, the action and something observable. Identify a design-only walkthrough before its first instruction.
5. **How do we know it worked?** Repeat the failure. Inspect the result and explain what a plausible wrong result would mean. Keep the answer after the reader has had a chance to reason.
6. **What can still go wrong?** Name the remaining uncertainty in the language of the case. The next chapter starts there.

For a decision chapter, the implementation may be a completed ownership table, an approval rule or a migration plan. For a lab, it should be an executable change and an observable result. For an incident, give readers the records first and let them diagnose the problem before showing the solution. An end-of-chapter checklist is useful when a reader can reuse it in a real design review. Repeating the introduction in bullet form adds little.

### Worked example for the transition from Chapter 14 to Chapter 15

**Proposed closing paragraphs of Chapter 14**

> Priya closes her browser. The broker is still offline, but the database contains her decision and both messages that must leave Requests. Oliver can restart the publisher without asking Priya to approve anything again.
>
> When the broker comes back, the publisher sends the allocation instruction. Fulfilment saves a job. Just then the worker loses its connection, and the broker never hears that the job was saved. A second worker receives the same instruction. What will stop it from creating another job?

**Proposed opening of Chapter 15**

> At 09:14 Oliver sees two deliveries of message M9. Maya asked for one database. Before he stops the second worker, he checks the job table. There is one row for allocation O7.
>
> That row tells him that a worker accepted the job. It tells him nothing about whether the broker heard back. A worker sends an **acknowledgement** to tell the broker it has finished handling a delivery. If that acknowledgement goes missing, the broker can offer the work again.
>
> The workers need a shared answer to a small question. Has Fulfilment already saved the effect of M9? A table called an **inbox** can hold that answer. To see why the timing of the write matters, first try saving the answer too early.

**How to develop the chapter**

| Step | Reader action | Observation and interpretation |
| --- | --- | --- |
| 1 | Save an inbox entry, commit it, then stop before inserting the job. Deliver M9 again. | The worker skips M9 and there is no O7. A record of receipt alone can conceal lost work. |
| 2 | Use one transaction for the inbox entry and O7. Stop between the writes, before commit. | Neither row survives. The next attempt can create both. |
| 3 | Commit both and suppress the acknowledgement. Deliver M9 again. | One retained inbox entry and one job remain. This gives a concrete meaning to idempotent handling, where repeating the input leaves the intended effect unchanged. |
| 4 | Deliver E9 to both Notifications and Timeline. Try a key containing only the message ID. | One subscriber loses its effect. Include tenant, logical subscriber and message identity in the production design. The existing single-tenant model can demonstrate the subscriber distinction. |
| 5 | Send M10 carrying the same intended O7. | The inbox sees a new message. The operation constraint protects the job. Compare the terms before classifying the second instruction as equivalent. |
| 6 | Ask whether the provider has already created the database. | The local job cannot answer. Use the provider’s operation lookup if available. Preserve uncertainty if the provider cannot establish the outcome. |

The current SQLite example in Chapter 14 supplies material for steps 2–4. Add explicit failure injection and an assertion for each new branch before describing it as executable. The provider investigation remains a design exercise. End Chapter 15 with one confirmed allocation and two screens that disagree about it. Chapter 16 can then open with the discrepancy.

### A concrete handoff for Chapters 18–23

Use the same synthetic input throughout the first three chapters of Part IV.

> Development database until sprint end

Chapter 18 labels it before any model runs. The resource is identifiable. The end date is missing. A correct response asks for the missing information. Chapter 19 shows a saved teaching response after decoding the runner’s outer response. This example is an authored fixture, with no claim about a particular model’s output.

```json
{"serviceCode":"database.dev","durationDays":null,"evidence":"until sprint end"}
```

Chapter 20 passes the object and original ticket to its validator. The expected result is `clarify`. Replace the null with 7. The current validator can return `candidate` because the phrase occurs in the ticket. That surprising result is the lesson. The seven-day catalogue limit cannot tell Maya when her sprint ends. Ask her for the duration and retain the correction with the input version.

Chapter 21 can answer a different question from an authorised document. What is the maximum duration allowed by Inventory? Let the document establish the limit while the employee supplies the requested duration. Chapter 22 adds the confirmed task to a plan. Chapter 23 lets the assistant explain its progress and tests an attempted approval against the same authority boundary.

## Revision map for all forty chapters

The chapter links lead to the current text. The proposed outcomes below describe the next edition. They do not assert that the full application already implements them.

### Part I · What does the service desk owe Maya?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [1 · Request](chapters/01-the-architecture-behind-a-simple-request.md) | Mark each part of Maya’s note as a request, a claim or a fact still to be established. Identify who can confirm each. | A case with separate terms, approval and availability. Interrupt one dependency. |
| [2 · Design pressures](chapters/01-the-architecture-behind-a-simple-request.md) | Stop email during approval. Decide which work may wait and which information must survive. Add a cross-tenant read as a second condition. | Observable requirements for failure and access. Pick the smallest check that can run locally. |
| [3 · Application tour](chapters/02-introducing-servicemind-our-reference-application.md) | Run the actor and duration matrix once. Record HTTP result, business answer and whether anything persisted. Leave generated registration for 9. | An executable acceptance contract for an advisory query and a clear list of missing capabilities. |
| [4 · Starting architecture](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) | Choose one deployment under the stated team constraints. Write the condition that would justify moving a worker later. Defer extraction and procurement. | A starting decision for a small team. Test it against the first change request. |

### Part II · Where should a change live?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [5 · Layers](chapters/04-rethinking-traditional-layered-architecture.md) | Trace a review-queue display field and a reviewer-assignment rule through the same layered application. Compare the files and tests each touches. | A change map showing which responsibilities should move together. |
| [6 · Vertical slices](chapters/05-understanding-vertical-slice-architecture.md) | Split checking and submitting. Specify separate inputs, results, side effects and feature folders. Show R42 acquiring its first complete terms. | Two feature contracts and one shared policy question. |
| [7 · Clean Architecture](chapters/06-combining-vertical-slices-with-clean-architecture.md) | Run the approval decision table without HTTP or storage. Change the entry adapter. Identify which dependency must point towards the rule. | A policy that permits an attempt and a precise contract for the write. Defer SQL to 10. |
| [8 · Modules](chapters/07-designing-a-modular-monolith.md) | Challenge a proposed Timeline update to the Requests status column. Identify the allowed writer and the evidence it needs from Fulfilment. | A table of allowed writes and one enforceable boundary. Place the first running slice inside that boundary. |
| [9 · Sinew](chapters/08-building-the-first-complete-feature-with-sinew.md) | Assemble query, handler, access declaration, generated registration and endpoint. Compare a direct rule test with an HTTP denial. | A tested dispatch path. The next operation needs a persistent decision in addition to a calculated answer. |
| [10 · Concurrency](chapters/09-modelling-business-rules-approvals-and-concurrency.md) | Interleave an edit and an approval in two orders. Run the database model and inspect the losing attempt, winning revision and rollback. | One decision D4 for revision 2. Determine what work that decision creates. |

### Part III · What happens after Priya closes the browser?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [11 · Messages](chapters/10-commands-queries-events-and-their-contracts.md) | Replace the ambiguous ProcessRequest message. Name M9 as the allocation instruction and E9 as the approval fact. Ask who is obliged to respond. | One directed command and one independently observed event. Specify what each recipient can rely on. |
| [12 · Contracts](chapters/10-commands-queries-events-and-their-contracts.md) | Run the old-reader fixture. Compare a harmless additional field with a change in the meaning of approval. | A compatible payload and a rejection case. Decide how long the browser must wait. |
| [13 · Handoff](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) | Lose the HTTP response after commit. Match the retry to the original receipt. Design the status and permitted next action. | A browser promise that requires recoverable outgoing work. |
| [14 · Outbox](chapters/12-reliable-messaging-with-the-transactional-outbox.md) | Interrupt the producer before commit and after commit. Compare a simple durable job with two stored messages. Restart the relay on paper. | D4, M9 and E9 survive together. Broker acceptance can still be followed by another delivery. |
| [15 · Duplicates](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) | Extend the fixture with receiver state. Test M9 twice, E9 at two subscribers and M10 for the same O7. Investigate an uncertain provider response. | One intended operation and a known or explicitly uncertain provider result. Ask what the user sees. |
| [16 · Delayed views](chapters/14-eventual-consistency-and-distributed-workflows.md) | Compare a paused activity consumer with a missing subscription. Deliver an earlier update after cancellation. Choose replay or reconstruction. | A trustworthy status view and recovery rule. A correct screen can still conceal unfinished cleanup. |
| [17 · Compensation](chapters/15-sagas-compensation-and-long-running-processes.md) | Let cancellation win before the provider returns Ref7. Restart during release K7. Verify an unrelated replacement remains untouched. | A durable process for one resource. The next part asks how to obtain valid terms from less precise requests. |

### Part IV · What should the assistant be trusted to do?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [18 · AI suitability](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) | Label ambiguous, corrected and negated tickets. Run the existing parser. Decide which mistakes would rule out a model even if average coverage rose. | A baseline, frozen examples and a scoring rule. |
| [19 · Local runner](chapters/17-obtaining-and-validating-structured-model-output.md) | Probe connectivity, then request the complete candidate shape. Decode the outer response and save an example or load the supplied fixture. | A candidate with a known source ticket and version, ready for validation. |
| [20 · Acceptance](chapters/17-obtaining-and-validating-structured-model-output.md) | Run that exact object through the validator. Change one field at a time. Show how a structurally valid invention slips through and how correction works. | A clarification request and a corrected candidate. The remaining question concerns the team’s policy. |
| [21 · Retrieval](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) | Retrieve Inventory’s limit while excluding a similar Finance passage. Revoke permission and repeat. Check whether the citation actually supports the answer. | An authorised explanation of the limit. Build a plan that uses confirmed terms. |
| [22 · Onboarding](chapters/20-building-an-event-driven-ai-onboarding-agent.md) | Establish a separate plan identity, draw its prerequisites and link R42. Run the five-task accounting exercise. Duplicate a success while a required task remains blocked. | A partial plan with a truthful status and a reason for a read-only assistant tool. |
| [23 · Delegation](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) | Call the status tool directly, try to approve, revoke the grant and reuse the conversation. Compare the server’s decisions. | A bounded grant. Test whether every entry path establishes identity as reliably. |

### Part V · What can Daniel prove without disclosing his score?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [24 · Identity](chapters/21-designing-identity-and-authorisation-boundaries.md) | Trace a human, a delegated call and a worker across the same access rules. Ask who can establish Daniel’s course completion when his employer cannot. | A trust decision that justifies asking an outside issuer for one fact. |
| [25 · Selective disclosure](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) | Work through a disclosure digest and inspect what the verifier receives. Decide which assertion the issuer must sign for the score to stay private. | The minimum claims Daniel should present and the questions still open about the presenter. |
| [26 · Verification](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) | Separate the verifier’s checks from the application write. Race two attempts to use the same challenge. Inspect the receipt for R84. | One accepted, time-bounded record. The next question is how long it remains useful. |
| [27 · Evidence in use](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) | Expire the evidence before O84 starts, then during the provider call. Explain why only one history can incur a release obligation. | A set of timing and recovery cases an environment must be able to reproduce. |

### Part VI · Can the team reproduce and recover the workflow?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [28 · Local environment](chapters/25-building-a-reproducible-local-development-environment.md) | Start the two containers, probe them and distinguish a restart from a fresh environment. Specify the remaining application integration tests separately. | A local dependency checklist and a statement of what remains untested. |
| [29 · Azure](chapters/27-mapping-the-reference-architecture-to-azure.md) | Map each local responsibility to a host, identity and messaging entity. Work through the case where a stopped relay leaves the queue empty. | A deployment diagram identifying what wakes each process and what access it requires. |
| [30 · Deployment](chapters/28-infrastructure-as-code-and-deployment-automation.md) | Change the failure-reason field while older workers are live. Specify the release order, the smoke test and when rollback becomes unsafe. | A versioned release record that an operator can use during an incident. |
| [31 · Diagnosis](chapters/29-observability-diagnostics-and-operational-recovery.md) | Give Oliver the records for a stalled case before showing the answer. Locate the last confirmed effect and choose the next safe action. | An incident timeline and a recovery decision. Remove part of the local history in a restore exercise. |
| [32 · Readiness](chapters/30-reliability-security-and-production-readiness.md) | Restore an older database while the provider retains the resource. Reconcile missing history and classify the 100 example cases against a previously chosen service objective. | A release decision with explicit remaining risks and a performance question worth measuring. |

### Part VII · Which change will actually shorten the wait?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [33 · Cost](chapters/31-understanding-the-cost-of-application-architecture.md) | Compare the work included in a direct call and in dispatch. Reject a misleading comparison that omits access checks. | A definition of equivalent work and a separate question about application startup. |
| [34 · Native AOT](chapters/32-source-generation-sinew-and-native-aot.md) | Publish both builds once. Test the same HTTP cases, including failures. Trace the extra response type through generated metadata. | Two qualified binaries for the recorded platform. |
| [35 · Measurement](chapters/33-measuring-application-and-workflow-performance.md) | Use those binaries. Read the ordered startup samples and explain the outlier. Separate this measured result from the illustrative backlog calculation. | A scoped performance claim and a backlog of 2,400 operations under the model’s assumptions. |
| [36 · Scaling](chapters/34-scaling-event-consumers-and-ai-workloads.md) | Reuse the 40 arrivals per second from 35. Cap the provider at 40 completions per second. Ask why two workers still cannot drain the backlog. Isolate model work and measure again. | A capacity decision that distinguishes a provider ceiling from process contention. Keep any second example in consistent units. |

### Part VIII · Which decisions survive a change of circumstances?

| Chapter | New decision and work for the reader | Result the next chapter can use |
| --- | --- | --- |
| [37 · Evolution](chapters/35-evolving-the-modular-monolith.md) | Use the contention symptoms from 36. Limit inference concurrency and compare a separate process under the same ownership. Reopen Chapter 4’s decision record. | A cheaper intervention tested against the original trigger. Identify what still requires independent ownership. |
| [38 · Extraction](chapters/36-when-to-introduce-microservices.md) | Add a team with independent release responsibility. Transfer an outstanding O7, including unresolved and cleanup work. Identify the moment the old writer stops. | A cutover plan whose correctness can be challenged independently of its technology. |
| [39 · Procurement](chapters/37-applying-the-architecture-to-another-business-domain.md) | Apply the reasoning to a changed supplier quote, reserved funds and an uncertain order. Decide when a refund or cancellation requires human agreement. | A counterexample to automatic reversal. Use it to challenge the final ServiceMind design. |
| [40 · Final review](chapters/38-architectural-lessons-and-future-evolution.md) | Give the reader the access history below. Ask for a decision before showing the analysis. Revisit Maya’s original need in the closing paragraph. | An architecture decision the reader can explain to an operator and transfer to their own application. |

## A stronger final examination

**The proposed case.** Maya cancels her onboarding plan. The provider confirms she is an Inventory contributor, but the history shows she already held that role before the plan started. Another team has since granted her a second role. The assistant suggests removing all Inventory access. Oliver has to decide what can safely be automated.

**What the reader receives.** Show the approved task, the provider’s original “already a member” result, the other team’s grant and the cancellation. Leave the answer off the first diagram. Ask the reader to draw the missing action and identify the owner, the evidence required and the status Maya should see.

**Worked decision.** Assuming cancellation only reverses access created by this plan, preserve both existing grants. Mark the plan cancelled and record why this task needs no release. The assistant can explain the result within its read grant. It cannot decide to revoke access. With a different history, where the plan created a distinct, revocable grant and no independent entitlement relies on it, stage a targeted removal and reconcile the result. When the provider cannot distinguish grants, record an unresolved review for the access owner. A company-wide offboarding instruction would be a different decision under a different authority.

The final paragraph can return to Alex’s first question about what Priya actually approved. Now the reader can answer a harder version. Which effects did that approval create, and which of them is the team entitled to undo?

## Revision order and acceptance

1. **Repair the case history and examples.** Check the introduction and Chapters 1, 6, 7, 10, 11, 18–22 and 40 against one timeline. Mark alternate histories at the point where they diverge. Align figure labels with the [identifier guide](READING-GUIDE.md).
2. **Prove the approach on Chapters 13–16.** Read the four chapters without the rest of the book. The reader should be able to point from a saved receipt to a pending instruction, a consumer’s committed effect and a delayed activity view. Each chapter should change the failure being investigated.
3. **Consolidate the remaining explanations.** Make one chapter responsible for each full listing and experiment. Use a short reminder where a concept returns. Combine related subtopics under a smaller set of meaningful headings. Retain useful worked examples and allow chapter lengths to vary.
4. **Revise the diagrams with the prose.** Ask what a reader can infer from each figure that they could not infer from the previous one. Distinguish code dependencies, message routes, transaction boundaries and task prerequisites visually. Explain the consequence of one changed arrow.
5. **Review as a reader.** After each chapter, ask a developer to say what changed, explain why the simpler choice failed or succeeded and show one piece of evidence. If they can answer using the preceding chapter alone, merge the explanation or introduce a genuine new decision.
6. **Check the edition after moving material.** Update lesson extraction, exercise references, figure numbering and companion packaging. Run the examples from the printed instructions, validate all three reader formats and keep this editorial review outside them.
