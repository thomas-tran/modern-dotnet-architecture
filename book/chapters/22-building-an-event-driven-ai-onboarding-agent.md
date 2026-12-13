# Chapter 22. Building an event-driven AI onboarding agent

An **AI agent** can select an operation or tool in response to a goal. A **tool** is an application capability exposed through a defined contract. An **onboarding plan** is a versioned set of tasks proposed for a new starter. A **workflow coordinator** tracks required task outcomes and decides when the plan is complete or needs intervention.

ServiceMind's flagship journey expands Maya's database request into five onboarding tasks. The assistant can draft the plan and explain progress. Requests validates and accepts its terms, Priya approves that revision, and task owners perform authorized work. This chapter provides the target design and a runnable completion model, rather than claiming that every integration already exists.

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
    C --> R[Repository task]
    C --> D[Database task]
    C --> T[Tools task]
    C --> W[Workspace task]
    C --> L[Training assignment]
    R --> O[Accounted task outcomes]
    D --> O
    T --> O
    W --> O
    L --> O
    O --> Status[Complete or needs intervention]
```

*Figure 22.1. The approved plan defines required work. The coordinator issues directed commands to task owners; independent observers consume progress facts. The assistant is a planner and permitted reader.*

## Preserve two kinds of version

The input version identifies the source request. The plan revision identifies accepted structured tasks. A model result for older input cannot replace the current accepted plan. Priya's approval refers to the exact plan revision she reviewed.

After approval, changing a project role or adding a task requires the chosen amendment policy. The first reference workflow uses cancellation and a linked replacement. A later reviewed amendment workflow can preserve identity while creating a new approved revision and new operation keys where appropriate.

A task completed under an old plan should not be mistaken for work authorized under new terms merely because its display name matches.

## Run a completion model

Save this as plan_lesson.py and run it with Python 3. It models the required task identities and current outcomes. It does not allocate resources.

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
5. **Start durable coordination.** Commit the approval and outgoing plan work together.
6. **Execute independently.** Each task owner creates its own durable operation and reports outcomes.
7. **Account for every requirement.** Complete only when all required business outcomes satisfy the approved policy.

## Handle partial failure

Suppose repository and workspace access succeed while the database provider times out. The plan needs a visible partial state and a reconciliation obligation for the database operation. Re-running the whole plan with fresh identities risks duplicate effects in the successful tasks.

Cancellation requires task-specific compensation. Revoke access created by this plan, while preserving access the employee already held. Release a newly allocated database by exact reference. Training assignment may need withdrawal or simply an audit note depending on its policy.

The coordinator tracks those obligations until they are resolved or escalated. A cancelled plan can still owe cleanup. Returning a single terminal Cancelled flag to operators would conceal that work.

## Give the assistant a bounded progress tool

The assistant can read a permitted projection containing task states and allowed next actions. It should not receive secrets, connection strings or complete credential evidence merely to explain why the database is pending.

A suggestion to retry becomes an application command subject to current policy. The assistant may be allowed to request a status explanation but forbidden to approve, release or widen access. Chapter 23 assigns those boundaries explicitly.

## Distinguish task identity from task attempt

The database task can have one logical identity and several attempts. Record its approved parameters and stable operation key separately from transient attempt records.

A retry after a network failure remains the original intended allocation. A newly approved plan with different duration may require a replacement operation. Reusing an old key can cause a provider to return the previous result, while allocating a fresh key for every retry can create duplicates. The coordinator must distinguish those cases.

The same distinction applies to the agent. Re-running a planning prompt creates another candidate analysis attempt. It cannot create a new approved plan revision unless Requests accepts it under the current source version and review policy.

## Explain a partial result to the employee

Suppose four tasks are ready and training assignment is temporarily unavailable. A message saying onboarding failed hides useful progress. A message saying complete hides unfinished work.

Return a permitted projection listing ready tasks, pending or blocked tasks and the next action. Keep secrets out of that projection. The assistant can use it to explain progress without gaining the ability to change approval or operate providers directly.

If partial access is allowed, state which resources may be used before full completion. That is a business policy with security implications, especially for contractors. A completion Boolean cannot express every relevant state.

## Preserve accountability for generated plans

A human reviewer should see the proposed task list, material parameters and relevant evidence, not merely an assistant's reassuring summary. The structured revision is the object of approval.

Record the model and prompt versions that produced the candidate, while keeping the accepted task terms authoritative. If an evaluation later reveals a model defect, the organisation can find affected suggestions without assuming every associated approved task is necessarily invalid.

This separation supports targeted investigation. A wrong suggestion caught by review differs from a wrong approved parameter that reached a provider. The recovery action follows the actual accepted state and external effect.

## Exercise and worked reasoning

Add one optional welcome notification. Should its failure prevent completion? State whether it is a required business task or a best-effort observer. Encode that choice in the completion rule rather than inferring it from the number of messages received.

Then duplicate a task result and deliver a late result from the previous plan revision. Require stable task accounting and reject or reconcile stale progress without changing the replacement plan. These cases make the onboarding example suitable for both reliability and performance experiments.

[Book contents](../CONTENTS.md) · [Previous chapter](21-retrieval-augmented-generation-and-knowledge-boundaries.md) · [Next chapter](23-governing-agent-identity-capabilities-and-human-approval.md)
