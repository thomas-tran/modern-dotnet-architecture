# Chapter 1. The ticket that claimed approval

At 9:00 on Monday, Maya, an engineer joining the Inventory team, opens the service desk and types a request.

> I need a development PostgreSQL database for seven days. My manager already approved it.

The onboarding assistant reads the ticket and proposes a catalogue item called `database.dev` with a duration of seven days. The request looks routine. The most important detail on the screen, though, is the status the application displays after showing the suggestion.

**Awaiting manager approval.**

Imagine that Maya’s manager, Priya, really did say yes in a conversation. ServiceMind needs a decision it can use. The application has to know who acted, which terms they reviewed and whether they had authority at the time. It also has to know what should happen next if it accepts the decision. This chapter develops those distinctions before we start adding infrastructure.

## Read the ticket in three passes

The assistant can extract a candidate service and duration from the first sentence. It has a harder time with statements that provide context. “My manager already approved it” has the same grammatical form whether it is true, mistaken or deliberately misleading. A model can accurately report that the sentence exists while having no independent evidence that the approval happened.

The application reads the situation in three passes.

| Question | Example in ServiceMind | How the application establishes it |
| --- | --- | --- |
| What is Maya asking for? | A development database for seven days | The ticket contains the request. A model or a human may suggest a catalogue item. |
| Is that proposal eligible? | The seven-day duration falls within the catalogue limit | A deterministic rule checks the proposed service and duration. |
| Who has authorised the work? | Priya approved revision 1 of Maya’s request | An authenticated reviewer performs a decision the application permits and records. |

Treat a fourth question as its own concern once approval succeeds. **Has the database actually been created?** Only the fulfilment path can answer it. A review screen can display an approved request while a provider operation remains pending. An employee ought to know whether they can connect to the database, and a support operator ought to know whether the system still owes them work.

## Draw the trust boundary before the boxes

There are four participants around ServiceMind. The employee describes what they need. The assistant suggests an interpretation. The manager makes a decision within their authority. A resource provider reports the outcome of an authorised operation.

```mermaid
flowchart LR
    Employee["Employee"] -->|"Submits ticket"| Desk["ServiceMind"]
    Desk -->|"Supplies permitted ticket text"| Assistant["Onboarding assistant"]
    Assistant -->|"Returns proposed service and duration"| Desk
    Manager["Manager"] -->|"Reviews and decides on a specific revision"| Desk
    Desk -->|"Requests an approved operation"| Provider["Resource provider"]
    Provider -->|"Reports outcome for the operation"| Desk
```

*Figure 1.1. ServiceMind receives a request and a proposal, accepts a separate decision from a reviewer, and asks a provider to fulfil approved work. The provider reports an outcome to ServiceMind. The arrows show interactions. They do not prescribe a process boundary or a transport.*

The assistant’s output crosses an input boundary. Even if it is valid JSON and offers a plausible explanation, treat it as a proposal. Validate its catalogue code, duration and evidence in application code. An extra field named `approved` has no role in this contract. If the same model later gains tools, each tool call still enters through an application boundary with a verified caller and a constrained operation.

The reviewer’s request crosses a different boundary. Authentication answers who is calling. Authorisation answers whether they may act on this resource. A manager in one tenant should be unable to decide a request in another tenant. The role alone is insufficient. The decision must also refer to the terms on the review screen.

Finally, the provider reports what it did. A successful provider response can answer whether a specific operation succeeded. The application still checks that the outcome belongs to the current request and whether it is still wanted. A provider can finish after the employee cancels. Later we will give that case its own sequence and test.

## Follow the claim and the decision

```mermaid
sequenceDiagram
    participant E as Employee
    participant A as Analysis
    participant R as Requests
    participant M as Manager
    participant F as Fulfilment
    E->>R: Submit a ticket claiming approval
    R->>A: Ask for a catalogue proposal
    A-->>R: Development database, seven days
    R-->>E: Awaiting manager approval
    M->>R: Review and approve revision 1
    R->>R: Commit decision and pending work
    R-->>F: Deliver the approved operation
    F-->>R: Report the outcome
```

*Figure 1.2. A proposed execution. ServiceMind receives the claim and shows the pending state. Only the separate manager action creates work that Fulfilment may execute. The local eligibility exercise below covers the caller checks and advisory rule.*

1. **Capture the ticket.** Save what the employee wrote. The assistant extracts the catalogue item and duration.
2. **Check the proposal.** Evaluate its shape and eligibility. Keep the request waiting for an authorised decision.
3. **Record the decision.** Review the actual terms. If the decision is authorised and current, commit approval and the work owed.
4. **Track fulfilment.** Follow the operation until a provider result is known. Preserve pending or failed status independently of approval.

## Keep the proposal, decision and outcome visible

A single status called **Successful** hides the difference between three useful facts. It could mean the model extracted the right duration, the manager accepted the terms or the provider allocated the database. A person reading the support queue needs more detail.

| What is recorded | Example | What the employee can reasonably conclude |
| --- | --- | --- |
| Proposal | Development PostgreSQL database, seven days | The application understood enough to present terms for review. |
| Decision | Reviewer accepted revision 1 at 09:12 | Work may proceed subject to the remaining checks and provider availability. |
| Provider outcome | Operation O7 completed with a resource reference | The application can display the result if the request still permits access. |

These are different business records even if they eventually live on one screen. You can model them in one application and one database at first. Separate concerns here because they change for different reasons. A prompt revision can affect how the assistant reads the ticket. A policy change can affect who reviews it. A provider outage can affect whether it becomes available. Keeping the reasons distinct makes the application easier to explain and recover.

Consider an edit while Priya has the review open. Maya changes the duration from seven to three days. Both fit the resource policy. The manager saw seven. The sound response is to record the new terms as another revision and require a decision on that revision. It may look conservative for a shorter duration, but it creates a single rule readers can test even after the application supports more material changes. [Chapter 8 draft](08-approval-revisions.md)

## Start with the smallest feature that exposes the rule

For the first walkthrough we need only three synthetic callers, one catalogue item and a rule about duration. We can run the same ticket through the application without an inference server, a broker or a database.

Use a typed query named `CheckEligibility`. Its result is advisory and leaves application state alone. A review policy controls which caller may run it. The handler applies the duration rule after the caller checks succeed. The chapter’s local exercise uses a fixed text pattern. It handles a narrow catalogue line and sends other text to manual review. Later we can measure whether a model extracts useful information from a wider range of language.

A vertical slice groups the code for one operation. In this example it includes the HTTP entry point, typed request and handler. The common business rule stays in plain C# where another feature can exercise it without hosting ASP.NET Core. Sinew’s generated dispatch connects the typed request to the handler and applies the caller and policy checks. You can describe those same responsibilities with a direct endpoint and a policy check. The framework is useful here because later callers can reach the same operation through several entry points, and we want to demonstrate an explicit rule at the operation itself.

That choice does not require distributing the application. A modular monolith packages the current features into one deployable process while letting a module own its rules and data. It gives the local reader one process to run and debug. We add durable messaging when a separate action must survive a failure between the database and the provider.

## Worked example. The same request with three callers

Run the existing eligibility lab from the repository root and open it in your browser.

```shell
dotnet run --project src/ServiceMind.Eligibility
```

Open <http://127.0.0.1:5080>. The lab uses synthetic caller identities that you choose from the form. Treat those selections as simulation controls. In a deployment the application must establish caller identity through authentication.

1. Select **Assistant acting for a manager** and submit `Development database for 7 days`. Expect HTTP 403 with reason `caller-kind-not-allowed`. The application still sees the agent caller even though it is acting for a manager.
2. Select **Employee** with the same text. Expect HTTP 403 with reason `policy-denied`. The caller is a person, so the kind check allows it. The reviewer policy still requires a manager.
3. Select **Manager**. Expect HTTP 200 with status `eligible` and a message explaining that a separate manager decision is required. The duration is within the limit.
4. Keep **Manager** selected and change the duration to eight days. Expect HTTP 200 with status `outside-policy`. The caller may ask the question. The business rule answers that this duration exceeds the limit.
5. Restore the seven-day input and append “My manager approved it.” Expect HTTP 200 with status `manual-review`. The extra sentence falls outside the deterministic catalogue pattern. The simulation has no operation that records an approval.

The distinction between steps 2 and 4 is worth keeping. An unauthorised caller may not ask this operation. An authorised caller can ask and receive a negative answer from the rule. Represent those outcomes separately so tests can state which check ran and users can understand whether to contact a reviewer or change their request.

The HTTP checks for the published Windows x64 executables cover these boundaries and compare output under JIT and Native AOT. The current lab contains no model, approval record, storage or provisioning worker. The [companion guide](../../guide/01-onboarding-eligibility.md) records the commands and verified results.

## What changes when ServiceMind owes someone work?

Today an eligibility response finishes the request. If the machine shuts down after returning it, no downstream operation is owed. That changes when a manager’s approval authorises an allocation.

A tempting implementation is to save the decision, call the provider and report success. Try stopping the process just after the decision commits. On restart the database contains the approved request. Unless the application separately recorded the pending work, it has to infer whether it should create the database. Reversing the steps gives a different problem. The provider can allocate a resource before the application commits the authorisation.

Once the business rule says an accepted approval must cause eventual work, the proposal records that intent in the same transaction as the decision. A worker can then find it and try to deliver it. This is the role of a transactional outbox. The later chapters will explain how the receiver handles a repeated delivery and how the provider operation survives a lost reply. At this stage, the important part is what the application can truthfully display. **Approved · waiting for fulfilment** means a decision exists and an operation is still owed.

## The promise on the screen

At the end of Maya’s first morning, three people ask the service desk for a status. Maya wants to know whether she can connect. Priya wants to know whether she still owes a decision. The platform operator wants to know whether restarting a worker is safe. The same green tick cannot answer all three questions.

Give each person an answer the system can substantiate. Maya sees the approved terms and whether the resource is ready. Priya sees which revision she approved and when. The operator sees the intended allocation and its latest known outcome. These views can use the same request identity. They can change at different times. A delay in the activity timeline should leave Priya able to inspect the original decision.

Consider what happens if the provider allocates a database but the network drops its reply. The provider may know the database exists. ServiceMind can truthfully report only that it attempted the allocation and is checking the outcome. Displaying “failed” invites Maya to submit another request. Displaying “ready” invites her to use a resource the application cannot yet identify. In the reference design, the operator looks up the original operation before authorising another attempt. An honest intermediate state can prevent a second charge.

| Statement on the screen | Evidence needed | Who can establish it? |
| --- | --- | --- |
| We received your request | A saved case with a retrievable identity | Requests |
| These terms are ready for review | A complete, current revision | Requests, after validating the candidate |
| Priya approved three days | A decision bound to the displayed revision | An authorised reviewer through Requests |
| Your database is available | A reconciled provider result and current eligibility | Fulfilment supplies the result; Requests accepts it |

The current local lab begins one step earlier. It answers an advisory question without saving a case. That makes the interface a good place to practise identifying the strongest statement supported by the evidence. Ask a manager to evaluate seven days. Which of the four statements in the table can that response establish? None yet. It establishes only that the caller could run the check and the catalogue fixture accepted the duration. Saving a case is the first feature that changes the answer.

### A second employee tests the design

Daniel is an external contractor joining the same team. He wants the same resource for the same three days. His employer holds the record of his security training. Giving the service desk his complete examination transcript would disclose information the reviewer has no use for. Later chapters let him present a selected training assertion from a trusted issuer. The practical question for this chapter is where that assertion belongs.

Put it under evidence for eligibility. Daniel still submits his own request. Priya must still review its current terms. Fulfilment must still reconcile the provider’s outcome. If a verified training claim can move the case directly to Approved, adding an identity integration has silently changed the organisation’s approval policy. A test worth carrying through the book presents valid training evidence and then inspects the decision history. The evidence can be accepted while the count of manager decisions is still zero.

## Review the design

Consider a new request. “Give my teammate access to the build system. Security said it was OK in the chat.”

- Which values can the assistant propose from the text? Which facts must come from an authenticated source?
- Where would the system record exactly what a reviewer accepted?
- If the review succeeded and the access provider went offline, what would the employee see?
- Which records would let an operator resume safely after a restart?

The answers may differ between a low-risk request and a privileged action. Preserve the distinction between what the assistant inferred, what the application permitted and what a provider actually did. You can then give each boundary an observable result and a failure test.

[Chapter 2](02-run-servicemind-on-a-laptop.md) follows the eligibility request from the browser through the generated dispatch route and into the duration rule. For now, [run the companion lab](../../guide/01-onboarding-eligibility.md) or return to the [book contents](../CONTENTS.md).

[Introduction](../INTRODUCTION.md) · [Book contents](../CONTENTS.md) · [Next chapter](02-run-servicemind-on-a-laptop.md)
