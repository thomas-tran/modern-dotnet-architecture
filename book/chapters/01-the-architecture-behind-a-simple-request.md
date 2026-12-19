# Chapter 1. The architecture behind a simple request

Put yourself at Alex’s desk when the original ticket arrives, before Maya changes the duration. Two phrases sit beside each other on his screen.

> “a development database for seven days”
>
> “Priya said the onboarding was fine”

Alex could put both into the same notes field. He could also copy the first into “Requested duration” and tick “Approved” on the strength of the second. Imagine Priya opening that record tomorrow. Which parts could she trace to Maya, and where would she look for a decision of her own?

ServiceMind starts by keeping a **case**, the saved record of the request. The **terms** are the details someone can review, such as the type of database and the number of days it will be available. The original ticket stays with the case. If Maya revises her request, Priya can still see which terms she reviewed.

The company defines which resources employees can request in a **catalogue**. It allows this development database for up to seven days. That rule answers the **eligibility** question. The separate **approval** question asks whether someone with authority agrees to let this particular request go ahead. Once both conditions are met, **fulfilment** obtains the resource from a **provider**, the system responsible for creating and managing the database.

These decisions shape the software. **Architecture** describes how an application divides responsibilities, how the parts work together and which decisions guide changes to the design. In ServiceMind, recognising a resource, judging its eligibility and creating it have separate responsibilities because each depends on different information.

## Separate a person, an account and a tenant

Priya uses an **account**, the identity the application recognises. ServiceMind also partitions access by **tenant**, an organisational boundary used to keep cases and permissions separate. Inventory is one tenant in this example. A manager in another tenant may have the same job title as Priya while having no access to Maya's case. Inventory and Finance name separate tenant partitions in the examples. A tenant may contain several teams, so matching the tenant does not establish a reviewer assignment.

A **boundary** marks a point where information or responsibility changes hands. Priya crosses one when she sends a decision from her browser to ServiceMind. ServiceMind crosses another when it asks the provider for a database. Creating the database is an **external effect** because it changes something outside ServiceMind's own records.

A **business rule** determines whether terms or an action are acceptable. A **policy** groups the rules used for a particular decision. A **use case**, also called an application operation, carries out one intention, such as checking eligibility or recording approval.

## Follow the information through four decisions

Maya’s message supplies a proposed resource and duration. It also contains a claim about approval. The application needs different evidence for each part of the process.

| Decision | Question | Information needed |
| --- | --- | --- |
| Interpretation | What does Maya want? | Her ticket and the available catalogue |
| Eligibility | Are those terms permitted? | The selected resource, duration and current policy |
| Approval | May this request proceed? | A verified reviewer, their authority and the terms they reviewed |
| Fulfilment | Has the resource been allocated? | The outcome of the provider operation |

An assistant can help interpret the sentence. It might suggest the catalogue entry for a development database and a duration of seven days. The application can then check those values against policy. A correct interpretation is valuable because it saves Maya from navigating a long catalogue, but it establishes only candidate terms.

The approval claim requires another source. Priya may have agreed in conversation, and Maya may be reporting that conversation accurately. ServiceMind still needs a decision associated with a reviewer and the specific terms they accepted. Recording that decision lets the organisation answer later questions about access, cost and responsibility.

Finally, an accepted approval creates work for the platform team. The application must obtain an allocation and associate the provider’s result with the original request. That result may arrive later than Priya’s decision. Representing the two facts separately lets Maya see useful progress during the wait.

## Identify the participants

A **context diagram** shows the application, the people using it and the external systems it interacts with. Read each labelled arrow as information moving between participants. The boxes in this view describe roles and systems; the deployment view in Chapter 4 will show what runs separately.

ServiceMind is the reference application we will develop. It sits between the people asking for resources, the people authorising them, and the systems providing them.

```mermaid
flowchart LR
    accTitle: Figure 1.1
    accDescr: The employee sends a resource request to ServiceMind and receives status and next actions. The manager reviews and decides in ServiceMind. The assistant returns proposed terms. Only an authorised allocation request goes to the provider, which returns its outcome.
    Maya[Employee] -->|Requests a resource| Desk[ServiceMind]
    Priya[Manager] -->|Reviews and decides| Desk
    Desk -->|Ticket for interpretation| Assistant[Assistant]
    Assistant -->|Proposed terms| Desk
    Desk -->|Authorised allocation request| Provider[Resource provider]
    Provider -->|Allocation outcome| Desk
    Desk -->|Status and next action| Maya
    class Maya,Priya person
    class Provider external
```

*Figure 1.1. The system context identifies the people and external systems involved. Arrows show information exchanged with ServiceMind. A box in this view can contain several responsibilities.*

This view answers who supplies information and who may act. An assistant and a database provider appear as participants because the application exchanges different information with each. Chapter 4 shows where the code for each responsibility runs.

Within ServiceMind, the work falls into understandable responsibilities. Requests keeps the case and its decisions. Analysis produces suggestions from submitted text. Fulfilment tracks the attempt to obtain a resource. Notifications informs participants about progress. Naming these responsibilities gives developers a vocabulary for discussing changes before deciding how many projects or processes to create.

**Alternatives.** Many teams draw these views with the C4 model, Simon Brown's approach to architecture diagramming. Its system context diagram plays the role of Figure 1.1, and its container, component and code levels zoom in from there. This book draws only the view a decision needs, so a later chapter can show deployment without a full set of levels. Adopt C4 when several teams must read each other's diagrams. Conway's law adds a force this chapter leaves aside: a design tends to copy the communication structure of the organisation that produces it. Here the responsibilities follow the information each decision needs. When separate teams will own Requests and Fulfilment, check that division against how those teams communicate. [The C4 model](https://c4model.com/) · [Conway's law](https://www.melconway.com/Home/Conways_Law.html)

## Walk through the successful request

A **sequence diagram** follows interactions over time. Each participant has a column. Read messages from top to bottom, following the labelled arrows between columns. An arrow back to the same participant represents work within it. The diagram below describes one successful execution, and the numbered walkthrough explains each step.

First follow a control history in which the seven-day terms stay unchanged and Priya reviews them through ServiceMind. We will then return to the open review and change one condition. The later worked case carries the three-day revision forward.

```mermaid
sequenceDiagram
    accTitle: Figure 1.2
    accDescr: Maya requests a seven-day database. ServiceMind checks the catalogue and reports that approval is pending. Priya sees the terms and approves them. ServiceMind records the approval and pending allocation, then calls the provider. Maya sees Ready only after the provider returns a resource reference.
    participant M as Maya
    participant S as ServiceMind
    participant P as Priya
    participant R as Resource provider
    M->>S: Request development database for seven days
    S->>S: Identify catalogue item and check duration
    S-->>M: Awaiting manager approval
    P->>S: Open the request
    S-->>P: Display resource, duration and requester
    P->>S: Approve the displayed terms
    S->>S: Record approval and pending allocation
    S-->>M: Approved, awaiting fulfilment
    S->>R: Allocate the authorised resource
    R-->>S: Return resource reference
    S-->>M: Resource ready
```

*Figure 1.2. The target workflow records a decision before requesting allocation. A sequence diagram shows the order of interactions in one scenario. It does not establish how the pending work survives a restart.*

1. **Receive the request.** ServiceMind creates a case that Maya can find again. Keeping the original text helps explain how the eventual terms were obtained.
2. **Establish the terms.** The application identifies the catalogue item and duration. If either remains uncertain, Maya supplies clarification before the case goes to review.
3. **Present the decision.** Priya sees the requester and complete terms. The application checks that she may decide this case.
4. **Record approval.** ServiceMind saves what Priya accepted and records the allocation it now owes.
5. **Track the provider operation.** The provider creates the database and returns a reference. ServiceMind associates that result with the intended operation.
6. **Expose the result.** Maya receives an available status and the information she is permitted to use.

Now consider a change between steps 3 and 4. Maya shortens the duration while Priya has the page open. The application needs a way to identify the terms Priya saw. We call that version a **review revision**. Later, the approval command will carry the expected revision, and the write will succeed only if those terms remain current. For now, the important consequence is that a decision belongs to particular terms.

## Ask what survives an interruption

The successful sequence leaves a question unresolved. At step 4 the application has recorded approval. At step 5 it asks another system to perform work. What happens if the application stops between them?

A **durable** record remains available after the application stops and starts again. A **transaction** groups changes that must become durable together. A successful **commit** accepts those changes as one unit. Chapter 10 examines the implications when two people try to make competing changes. After restart, a durable record of approval is useful to Priya. Maya still needs the database. The system therefore needs a durable description of the unfinished allocation too. Without one, an operator has to infer what should have happened from the visible status.

Move the interruption to the next boundary. The provider creates the resource, but its response is lost. A **timeout** means a caller stopped waiting for an answer. ServiceMind cannot tell from a timeout alone whether the allocation happened. Repeating the request could create another database. Alex needs an operation identity that lets him query the provider or reconcile the outcome.

These cases reveal two different responsibilities. The application must remember work that has been accepted, and it must recover uncertain external outcomes. Later chapters introduce the transaction and messaging mechanisms. We first establish the behaviour those mechanisms must support.

| Interruption | What the user needs | What the design must retain |
| --- | --- | --- |
| After submission | A way to find the case | Case identity and submitted information |
| After approval | A truthful pending status | Decision and unfinished allocation |
| After provider acceptance | Protection against a repeated allocation | Operation identity and reconciliation state |

## Follow the case through a change of terms

Return to the point before approval in the control history. Maya now changes the request from seven days to three. Her case keeps its identity. This changed-terms history is the one we carry into the implementation chapters. The original ticket and the accepted terms serve different purposes. The ticket explains how the request began. The revision introduced above identifies the complete terms presented for a decision.

Suppose Priya still has the seven-day page open. She can be the right manager and still be looking at the wrong version. If she clicks **Approve**, ServiceMind can ask her to reopen the case and review the three-day version. It must be possible to tell later whether there was a decision about those three days or merely an attempt to approve an outdated page.

The same separation will matter when somebody besides Maya supplies information. An assistant can suggest a duration from ticket text. Daniel can present evidence that he completed a course. Each contribution answers a different question about a case. The rules for accepting those facts still belong to the application.

Save the complete listing as Chapter01.cs outside another project. With .NET 10, run `dotnet run --file Chapter01.cs`.

The listing gives each kind of contribution one owner. Maya's three-day terms are review revision 2, while the seven-day page Priya still has open shows revision 1. Before running it, predict the outcome for the ticket's claim that Priya agreed.

```csharp
// Maya changed seven days to three, so her case is at review revision 2.
var pending = new Case(Revision: 2, Approved: false);
var approved = pending with { Approved = true };

(string, Case, Input, Outcome)[] cases =
[
    ("Maya proposes three days", pending, new("Maya", "terms", 2, 3), Outcome.AwaitingReview),
    ("assistant suggests seven days", pending, new("Assistant", "terms", 2, 7), Outcome.Candidate),
    ("Maya asks for eight days", pending, new("Maya", "terms", 2, 8), Outcome.Ineligible),
    ("ticket says Priya agreed", pending, new("Maya", "approval", 2), Outcome.Refused),
    ("Priya approves revision 2", pending, new("Priya", "approval", 2), Outcome.Approved),
    ("Priya approves the seven-day page", pending, new("Priya", "approval", 1, 7), Outcome.Stale),
    ("provider replies before approval", pending, new("Provider", "result", 2), Outcome.Refused),
    ("provider replies after approval", approved, new("Provider", "result", 2), Outcome.Ready)
];

foreach (var (description, state, input, expected) in cases)
{
    var actual = Intake.Accept(input, state);
    Console.WriteLine($"{description} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(description);
}

record Case(int Revision, bool Approved);
record Input(string From, string Claim, int Revision, int Days = 0);
enum Outcome { AwaitingReview, Candidate, Ineligible, Refused, Approved, Stale, Ready }

static class Intake
{
    // Each kind of claim has one owner. The catalogue allows one to seven days.
    public static Outcome Accept(Input input, Case current) => (input.From, input.Claim) switch
    {
        (_, "terms") when input.Days is < 1 or > 7 => Outcome.Ineligible,
        ("Maya", "terms") => Outcome.AwaitingReview,
        ("Assistant", "terms") => Outcome.Candidate,
        ("Priya", "approval") when input.Revision != current.Revision => Outcome.Stale,
        ("Priya", "approval") => Outcome.Approved,
        ("Provider", "result") when current.Approved => Outcome.Ready,
        _ => Outcome.Refused
    };
}
```

The same words lead to different outcomes because each source answers a different question. Seven days from the assistant is only a candidate. Priya's own approval is stale when it names revision 1. A provider result means Ready only after an approval exists.

## Exercise the reasoning

Consider a request for access to a source repository. The ticket says that the project lead agreed in chat.

Write down what the ticket establishes, what the project lead must confirm and what the repository provider must report. Then interrupt the process immediately after approval. Describe what the employee should see and what an operator needs to resume the work.

Try writing the employee’s status twice. Immediately after the decision, “Your contributor access was approved and is waiting to be granted” is accurate. “You can push a change now” would need evidence from the repository provider. A day later the employee might be able to push, yet Alex still needs to know which grant enabled it. That distinction matters if Maya already had access when this ticket arrived. Save the requested role, the reviewed terms and the provider’s grant as separately identifiable facts.

## Run, expect, break

**Run.** Save the listing from "Follow the case through a change of terms" as Chapter01.cs in an empty directory outside another project, then run it from that directory.

```powershell
dotnet run --file Chapter01.cs
```

**Expect.** Eight lines and no exception. The three approval lines show that a decision needs both the right source and the current terms:

```text
ticket says Priya agreed -> Refused
Priya approves revision 2 -> Approved
Priya approves the seven-day page -> Stale
```

**Break.** In `Intake.Accept`, change `("Priya", "approval") => Outcome.Approved,` to `(_, "approval") => Outcome.Approved,` and run it again. The fourth line becomes `ticket says Priya agreed -> Approved`, and the program stops with `System.InvalidOperationException: ticket says Priya agreed`. A rule that reads only what a message claims, and not who supplied it, turns Maya's report of a conversation into Priya's decision. Apply the same test to the repository-access exercise above: name the source of each fact before recording it.

Chapter 2 turns these observations into architectural requirements. We will examine how reliability, security and ease of change influence the design, and why improving one property can create work elsewhere.

[Book contents](../CONTENTS.md) · [Next chapter](02-understanding-the-forces-that-shape-software-architecture.md)
