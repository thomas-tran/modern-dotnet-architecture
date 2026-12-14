# Chapter 22. Building an event-driven AI onboarding agent

An **AI agent** can select an operation or tool in response to a goal. A **tool** is an application capability exposed through a defined contract. An **onboarding plan** is a versioned set of tasks proposed for a new starter. A **workflow coordinator** tracks required task outcomes and decides when the plan is complete or needs intervention.

The database case R42 was the first implemented task within Maya's wider Inventory onboarding request. Now develop the accepted plan P12 for the rest of that request. Maya needs more than a database to start work. Her onboarding also requires access to the Inventory repository and collaboration tools, a development workspace and a training assignment. The assistant can draft the plan and explain progress. Requests validates and accepts its terms, Priya approves that revision, and task owners perform authorised work. Trace the full plan in the design walkthrough and run the self-contained exercise to test how duplicate results and blocked tasks affect completion.

## Define the five-task plan

The example includes repository access, a development database, collaboration tools, a development workspace and training assignments. Assign each task a stable logical key within the plan revision.

A plan is more than five natural-language bullet points. Each accepted task needs a known catalogue type, validated parameters, ownership and completion criteria. A repository task names a permitted project and role. A database task includes duration. An existing workspace may be reused according to policy rather than created again.

The assistant cannot add a provider command or arbitrary script that the catalogue has never defined. An unsupported task remains a clarification or manual action.

## Establish dependencies before parallelism

Some tasks can execute concurrently. Others depend on prerequisites. For the teaching example, repository and workspace access require the relevant evidence checks. Training assignment itself can be scheduled without claiming that training is already complete.

Model those relationships in the approved plan, not in an unversioned prompt. Otherwise a prompt change could silently alter the obligations of an already approved cohort.

```mermaid
flowchart TB
    Text[Starter request] --> AI[Assistant drafts candidate]
    AI --> V[Requests validates plan]
    V --> H[Human approves plan revision]
    H --> C[Durable coordinator]
    C --> Gate[Check current prerequisites]
    Evidence[Completed training evidence] --> Gate
    Gate --> R[Repository task]
    C --> D[Check accepted R42 database outcome]
    C --> T[Tools task]
    Gate --> W[Workspace task]
    C --> L[Training assignment]
    R --> O[Accounted task outcomes]
    D --> O
    T --> O
    W --> O
    L --> O
    O --> Status[Complete or needs intervention]
```

*Figure 22.1. The approved plan defines required work. The coordinator checks task prerequisites and issues required work to its owner. Completed training evidence is separate from assigning training. Reuse of R42 requires its own current check. Independent observers consume progress facts. The assistant is a planner and permitted reader. This figure shows the task paths. The independent observers sit outside the completion decision.*

## Decide what needs a model

The assistant can interpret a ticket and propose a plan. The coordinator already has an approved task list, named prerequisites and a rule for when the case is complete. Those records give ordinary application code enough information to decide which task to start next. A database worker and a training worker can execute independently without each having a model.

Consider adding a second assistant to check a proposed plan. If the check is whether a duration exceeds seven days, a rule can answer it directly from the catalogue. A second model might be useful if a separately scoped role must compare a complex request with independent source material. That experiment would need evidence that it catches meaningful errors often enough to justify the extra calls and handoff.

Start with Maya's sentence “I need the repository and a database until the sprint ends.” The planner can suggest the repository and database tasks. It should ask for a duration if the sprint end is unavailable. A second model receiving the same missing information cannot establish the date. Ask Maya or read an authorised source that can supply it.

If a separate planning role earns its place, pass a **handoff**, a record that identifies the work another participant is taking over. Include the case, the input version and permitted fields, then validate the returned result against the same source version. An output that arrives after Maya corrects the ticket stays attached to the old attempt. It cannot replace a newer plan. [Multi-Agent AI Engineering](https://www.packtpub.com/en-in/product/multi-agent-ai-engineering-9781806690879)

## Preserve two kinds of version

The input version identifies the source request. The plan revision identifies accepted structured tasks. A model result for older input cannot replace the current accepted plan. Priya's approval refers to the exact plan revision she reviewed.

After approval, changing a project role or adding a task requires the chosen amendment policy. The first reference workflow uses cancellation and a linked replacement. A later reviewed amendment workflow can preserve identity while creating a new approved revision and new operation keys where appropriate.

A task completed under an old plan should not be mistaken for work authorised under new terms merely because its display name matches.

## Make approval reviewable with concrete task terms

Maya's umbrella ticket asks for contributor access to Inventory's repository, a development database, collaboration tools, a workspace and required training. Its database case R42 already reached three-day review revision 2 and decision D4. P12 records a separate plan revision covering the additional tasks and the rule for reusing that accepted database outcome. Priya reviews the plan's exact scope. Plan revision 2 and R42 review revision 2 are different counters, even when their displayed values happen to match.

The coordinator will create **one operation identity per accepted task intention**. For the database task it first checks whether the current permitted R42 outcome satisfies the plan. It references the existing O7 and does not issue a second allocation. If it is blocked, expired or cancelled, the plan needs the chosen new authority and replacement path. A key such as O7 names database work across provider attempts. The source task key helps a human find that work inside revision 2.

| Task key | Priya sees in revision 2 | Condition before execution | Recorded completion |
| --- | --- | --- | --- |
| repository | Inventory repository, contributor role | Current repository and training policy | Intended role confirmed for Maya's account |
| database | Development database, three days | Current catalogue and allocation policy | O7 reconciled to an accepted resource result |
| tools | Inventory collaboration workspace, member role | Current team membership | Existing membership confirmed or one grant recorded |
| workspace | Inventory development workspace, standard profile | Current access and training policy | Existing eligible workspace linked or new one confirmed |
| training | Assign the required starter course | Accepted course and employee association | Assignment recorded for Maya's account |

Training appears in two different places. The training task finishes when the assignment is recorded. A prerequisite about completed training requires evidence of actual completion. If the assignment is present but the completion evidence is absent, the repository and workspace owners still wait or report a block under the chosen policy.

### Review the durable records after approval

1. **Find the approved plan.** Read the revision and verify the persisted database duration is three days.
2. **Find its launch obligation.** Identify the command recorded with Priya's decision.
3. **Find the task ledger.** A ledger is the coordinator's record of required task identities and accepted outcomes. Each entry belongs to revision 2. Find O7 under database.
4. **Check foreign results.** An outcome for an older plan, different task key or different operation cannot advance this ledger. Route an identifiable old external effect to its original owner for reconciliation.
5. **Check the employee projection.** If tools is ready and workspace is blocked, show both facts and the next permitted action. Count an established outcome once.
6. **Check partial access policy.** Record whether Maya may use ready resources before the plan completes. Access decisions still use current authority.

This is a design walkthrough. Use the runnable completion model next to verify the smaller accounting rule. Its input is an already accepted set of required tasks.

## Run a completion model

Save this as plan_lesson.py and run it with Python 3. It models the required task identities and current outcomes. The model exercises the completion rule with fixture states.

```python
required = {"repository", "database", "tools", "workspace", "training"}
outcomes = {}

def record(task, result):
    if task not in required:
        raise ValueError("unknown task")
    if task in outcomes and outcomes[task] != result:
        raise ValueError("conflicting terminal outcome")
    outcomes[task] = result

def status():
    if any(value == "blocked" for value in outcomes.values()):
        return "needs-intervention"
    if required == set(outcomes) and all(v == "ready" for v in outcomes.values()):
        return "complete"
    return "pending"

for task in sorted(required - {"database"}):
    record(task, "ready")
record("repository", "ready")
assert status() == "pending"
record("database", "blocked")
assert status() == "needs-intervention"
assert len(outcomes) == 5
print("Five accounted tasks; blocked database keeps onboarding incomplete.")
```

The repeated repository outcome leaves one task entry. Four successes and one blocked task produce an actionable state. Counting five responses would incorrectly call the plan complete. A real coordinator also needs nonterminal attempts, authority, persistence and guarded transitions.

## Follow one plan through approval

```mermaid
sequenceDiagram
    participant A as Assistant
    participant R as Requests
    participant P as Priya
    participant C as Coordinator
    participant F as Task owner
    A->>R: Candidate plan for current input
    R->>R: Validate and accept revision 2
    P->>R: Approve displayed revision 2
    R->>R: Commit decision and plan obligation
    R-->>C: Start approved plan
    C-->>F: Execute task with stable operation key
    F-->>C: Record task outcome
    C-->>R: Plan progress or completion
```

*Figure 22.2. The durable handoff begins after human approval. Individual task attempts retain stable identities through retries.*

1. **Capture the starter context.** Use trusted employee and team data. Keep model text from assigning identity.
2. **Draft candidate tasks.** Supply permitted catalogue choices and return structured proposals.
3. **Validate dependencies.** Ensure every task type and parameter has a defined owner and prerequisite.
4. **Accept and review a revision.** Show the human the exact scope, durations and consequences.
5. **Start durable coordination.** Commit the plan approval and outgoing plan work together. A database task that references R42 uses its existing outcome only after the current reuse check.
6. **Execute independently.** Each task owner creates its own durable operation and reports outcomes.
7. **Account for every requirement.** Complete only when all required business outcomes satisfy the approved policy.

## Handle partial failure

Suppose repository and workspace access succeed while the database provider times out. The plan needs a visible partial state and a reconciliation obligation for the database operation. Re-running the whole plan with fresh identities risks duplicate effects in the successful tasks.

Cancellation requires task-specific compensation. Revoke access created by this plan, while preserving access the employee already held. Release a newly allocated database by exact reference. Training assignment may need withdrawal or simply an audit note depending on its policy.

The coordinator tracks those obligations until they are resolved or escalated. A cancelled plan can still owe cleanup. Returning a single terminal Cancelled flag to operators would conceal that work.

## Give the assistant a bounded progress tool

The assistant can read a permitted projection containing task states and allowed next actions. It should not receive secrets, connection strings or complete credential evidence merely to explain why the database is pending.

A suggestion to retry becomes an application command subject to current policy. The assistant may be allowed to request a status explanation but forbidden to approve, release or widen access. Chapter 23 assigns those boundaries explicitly.

## Explain a partial result to the employee

Suppose four tasks are ready and training assignment is temporarily unavailable. A message saying onboarding failed hides useful progress. A message saying complete hides unfinished work.

Return a permitted projection listing ready tasks, pending or blocked tasks and the next action. Keep secrets out of that projection. The assistant can use it to explain progress without gaining the ability to change approval or operate providers directly.

If partial access is allowed, state which resources may be used before full completion. That is a business policy with security implications, especially for contractors. A completion Boolean cannot express every relevant state.

## Preserve accountability for generated plans

A human reviewer should see the proposed task list, material parameters and relevant evidence, not merely an assistant's reassuring summary. The structured revision is the object of approval.

Record the model and prompt versions that produced the candidate, while keeping the accepted task terms authoritative. If an evaluation later reveals a model defect, the organisation can find affected suggestions without assuming every associated approved task is necessarily invalid.

This separation supports targeted investigation. A wrong suggestion caught by review differs from a wrong approved parameter that reached a provider. The recovery action follows the actual accepted state and external effect.

## Match a task result to what Priya approved

The case groups the journey, the plan revision fixes the approved terms, and a task key identifies a requirement in that plan. The external operation key stays stable across execution attempts. A repeated database result for O7 still belongs to the original database task. Repeating a planning prompt creates another suggestion tied to its source input.

Give the coordinator a simple acceptance test. Revision 2 needs a database and repository access. The provider sends two successful results for O7 while the repository task is blocked. The database contributes one successful result. The plan remains incomplete because one required task is blocked. Now deliver a repository result from an earlier plan. It can help reconcile that earlier plan, while the current revision still needs its own accepted result.

Use the plan revision, task key and operation key to make that distinction inspectable. Save attempts for diagnosis, but derive progress from the outcomes of the current approved tasks.

## Explain the dependency graph

A **dependency graph** describes which tasks require outcomes from other tasks. In the teaching plan, current training evidence can be a prerequisite for access work. A training assignment is different from completed training. Treating the assignment as proof of completion would bypass the very prerequisite the graph represents.

A graph can contain independent branches. Collaboration tools may proceed while a database waits for its provider, if the approved policy allows that partial state. The coordinator issues each ready task when its prerequisites and current authority are satisfied.

Reject a cycle such as task A requiring B while B requires A. Neither can start under that graph. Validate dependencies before approval so Priya sees an executable plan rather than five individually plausible tasks that can never finish.

## Walk a partial completion without losing intent

1. **Approve one exact revision.** Record which five task keys are required and which can proceed independently.
2. **Issue ready work.** Give each owner its original operation key and the terms needed for that task.
3. **Record three successes.** Preserve their references without declaring the entire case complete.
4. **Receive a duplicate success.** Match its task and operation. The required completion count remains three.
5. **Receive a database timeout.** Record uncertainty and reconcile that operation. Do not silently create another database task.
6. **Block workspace access on evidence.** Surface the missing prerequisite and the permitted next action.
7. **Evaluate the plan.** It remains incomplete, with separate pending, uncertain and blocked reasons.

The completion lesson earlier in the chapter models the identity accounting. The durable coordinator must add transactions, incoming-message deduplication, current-state guards and recovery after restart.

## Keep the agent's value visible

The assistant can turn an employee's narrative into a draft that a person can correct. It can identify missing details and explain the current state using a permitted status projection. Those are meaningful capabilities even when it cannot approve or administer providers.

After a blocked task, the assistant might say that current training evidence is required before workspace access. That explanation should come from an authoritative reason code and permitted supporting context. It should not invent a training waiver to make the conversation appear complete.

This design also supports a useful demonstration. Show the candidate plan, a human correction, approval of that revision, independent task progress, an injected provider failure and recovery under the original operation identity. Measure successful plans and time to useful status. A polished generated plan alone demonstrates only the interpretation stage.

The flagship scenario joins the book's pillars because each has a distinct job. Slices implement understandable task intentions. Events carry established outcomes across time. Deterministic policy and human authority govern acceptance. The agent helps people navigate that system without replacing its ownership.

## Exercise and worked reasoning

Add one optional welcome notification. Should its failure prevent completion? State whether it is a required business task or a best-effort observer. Encode that choice in the completion rule rather than inferring it from the number of messages received.

Then duplicate a task result and deliver a late result from the previous plan revision. Require stable task accounting and reject or reconcile stale progress without changing the replacement plan. These cases make the onboarding example suitable for both reliability and performance experiments.

[Book contents](../CONTENTS.md) · [Previous chapter](21-retrieval-augmented-generation-and-knowledge-boundaries.md) · [Next chapter](23-governing-agent-identity-capabilities-and-human-approval.md)
