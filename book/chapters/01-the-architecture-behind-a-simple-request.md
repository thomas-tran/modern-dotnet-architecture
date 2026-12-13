# Chapter 1. The architecture behind a simple request

On her first morning with the Inventory engineering team, Maya opens the company service desk and enters a request.

> I need a development database for seven days. My manager already approved it.

For Maya, success means receiving connection details so she can begin work. For Priya, her manager, it means granting a limited resource to someone on her team. For Alex, the platform engineer, it means creating an allocation that can be traced, supported and eventually removed. Each person sees part of the same process.

A developer could begin with a form and a method called CreateDatabase. Before writing that method, however, the team needs to decide what the application is allowed to conclude from Maya’s message. Does it have enough information to create the resource? Who may authorise the allocation? What should happen if the provider takes longer than the browser will wait?

These questions introduce software architecture through an ordinary piece of business work. In this chapter we will follow the request from intake to fulfilment and identify the responsibilities that the rest of the book will implement. The full journey describes the target application. Chapter 3 introduces the smaller executable from which we will build it.

## Begin with the outcome

Software architecture concerns the structure of a system and the decisions that shape its behaviour and evolution. In a business application, those decisions connect a user’s goal to the code, data and infrastructure needed to fulfil it. They determine where a rule belongs, which component may change a record, and how work continues when a dependency becomes unavailable.

The distinction matters even in a small application. A service desk can have a pleasant interface and still create duplicate databases after a timeout. It can store every ticket and still lose the instruction to provision an approved resource. It can correctly identify a manager while allowing that manager to approve a request belonging to another organisation.

Start with a concrete outcome. Maya needs one development database, within the permitted duration, allocated after an authorised decision. She also needs to distinguish a request awaiting review from a database she can use. This gives the team something more precise to design than a generic ticket-processing service.

A **business rule** determines whether an action is acceptable. For this example, the catalogue limits development databases to seven days. An **application operation** carries out a particular user intention, such as submitting a request or recording approval. An **external effect** changes a system beyond the application’s own records, such as asking a provider to allocate a database. We will use these terms throughout the book.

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

ServiceMind is the reference application we will develop. It sits between the people asking for resources, the people authorising them, and the systems providing them.

```mermaid
flowchart LR
    Maya[Employee] -->|Requests a resource| Desk[ServiceMind]
    Priya[Manager] -->|Reviews and decides| Desk
    Desk -->|Ticket for interpretation| Assistant[Assistant]
    Assistant -->|Proposed terms| Desk
    Desk -->|Authorised allocation request| Provider[Resource provider]
    Provider -->|Allocation outcome| Desk
    Desk -->|Status and next action| Maya
```

*Figure 1.1. The system context identifies the people and external systems involved. Arrows show information exchanged with ServiceMind. A box in this view can contain several responsibilities.*

The diagram deliberately leaves the internal code organisation open. At this stage we need agreement on who supplies information and who may act. An architectural diagram becomes misleading when a reader assumes that every box must be a separately deployed service. We will draw deployment boundaries explicitly in Chapter 4.

Within ServiceMind, the work falls into understandable responsibilities. Requests keeps the case and its decisions. Analysis produces suggestions from submitted text. Fulfilment tracks the attempt to obtain a resource. Notifications informs participants about progress. Naming these responsibilities gives developers a vocabulary for discussing changes before deciding how many projects or processes to create.

## Walk through the successful request

Suppose Maya submits complete terms and Priya reviews them through ServiceMind.

```mermaid
sequenceDiagram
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

After restart, a durable record of approval is useful to Priya. Maya still needs the database. The system therefore needs a durable description of the unfinished allocation too. Without one, an operator has to infer what should have happened from the visible status.

Move the interruption to the next boundary. The provider creates the resource, but its response is lost. ServiceMind cannot tell from a timeout alone whether the allocation happened. Repeating the request could create another database. Alex needs an operation identity that lets him query the provider or reconcile the outcome.

These cases reveal two different responsibilities. The application must remember work that has been accepted, and it must recover uncertain external outcomes. Later chapters introduce the transaction and messaging mechanisms. We first establish the behaviour those mechanisms must support.

| Interruption | What the user needs | What the design must retain |
| --- | --- | --- |
| After submission | A way to find the case | Case identity and submitted information |
| After approval | A truthful pending status | Decision and unfinished allocation |
| After provider acceptance | Protection against a repeated allocation | Operation identity and reconciliation state |

## Understand how the example grows

The seven-day database gives us a manageable first journey. An onboarding request can later include repository access, collaboration tools, a development workspace and training. Some tasks can run independently. Others require prerequisites. Partial success raises questions about retrying, cancelling and reporting progress.

AI introduces another source of uncertainty. A model can make a plausible suggestion from an ambiguous ticket. The application must validate that suggestion and associate it with the text it analysed. An old suggestion arriving after an edit should leave the current review intact.

External contractors introduce evidence from outside the organisation. Daniel may need to demonstrate completed training without sharing an examination score. Selective disclosure can reduce the information ServiceMind collects. The application still determines whether the evidence meets its policy and who may approve the resulting request.

Each extension adds a requirement to the same journey. We will introduce its mechanisms when we can explain the decision they serve.

## Exercise the reasoning

Consider a request for access to a source repository. The ticket says that the project lead agreed in chat.

Write down what the ticket establishes, what the project lead must confirm and what the repository provider must report. Then interrupt the process immediately after approval. Describe what the employee should see and what an operator needs to resume the work.

A workable answer identifies the requested repository and role as candidate terms, records a decision from an authorised reviewer, and treats granted access as a later provider outcome. The pending instruction must survive approval. If the provider times out, the operator needs to investigate the original attempt before granting access again.

Chapter 2 turns these observations into architectural requirements. We will examine how reliability, security and ease of change influence the design, and why improving one property can create work elsewhere.

[Book contents](../CONTENTS.md) · [Next chapter](02-understanding-the-forces-that-shape-software-architecture.md)
