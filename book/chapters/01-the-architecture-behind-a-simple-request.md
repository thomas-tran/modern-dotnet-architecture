# Chapter 1. The architecture behind a simple request

Before Priya can approve anything, ServiceMind has to decide what to show her. Maya's ticket asks for a development database for seven days and says her manager has already agreed. Alex, who manages development resources, needs both the exact request and an approval he can check later. Which parts of Maya's message should the application carry forward?

ServiceMind starts by keeping a **case**, the saved record of the request. The **terms** are the details someone can review, such as the type of database and the number of days it will be available. The original ticket stays with the case. If Maya revises her request, Priya can still see which terms she reviewed.

The company defines which resources employees can request in a **catalogue**. It allows this development database for up to seven days. That rule answers the **eligibility** question. The separate **approval** question asks whether someone with authority agrees to let this particular request go ahead. Once both conditions are met, **fulfilment** obtains the resource from a **provider**, the system responsible for creating and managing the database.

These decisions shape the software. **Architecture** describes how an application divides responsibilities, how the parts work together and which decisions guide changes to the design. In ServiceMind, recognising a resource, judging its eligibility and creating it have separate responsibilities because each depends on different information.

## Separate a person, an account and a tenant

Priya uses an **account**, the identity the application recognises. ServiceMind also partitions access by **tenant**, an organisational boundary used to keep cases and permissions separate. Inventory is one tenant in this example. A manager in another tenant may have the same job title as Priya while having no access to Maya's case.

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
    Maya[Employee] -->|Requests a resource| Desk[ServiceMind]
    Priya[Manager] -->|Reviews and decides| Desk
    Desk -->|Ticket for interpretation| Assistant[Assistant]
    Assistant -->|Proposed terms| Desk
    Desk -->|Authorised allocation request| Provider[Resource provider]
    Provider -->|Allocation outcome| Desk
    Desk -->|Status and next action| Maya
```

*Figure 1.1. The system context identifies the people and external systems involved. Arrows show information exchanged with ServiceMind. A box in this view can contain several responsibilities.*

This view answers who supplies information and who may act. An assistant and a database provider appear as participants because the application exchanges different information with each. Chapter 4 shows where the code for each responsibility runs.

Within ServiceMind, the work falls into understandable responsibilities. Requests keeps the case and its decisions. Analysis produces suggestions from submitted text. Fulfilment tracks the attempt to obtain a resource. Notifications informs participants about progress. Naming these responsibilities gives developers a vocabulary for discussing changes before deciding how many projects or processes to create.

## Walk through the successful request

A **sequence diagram** follows interactions over time. Each participant has a column. Read messages from top to bottom, following the labelled arrows between columns. An arrow back to the same participant represents work within it. The diagram below describes one successful execution, and the numbered walkthrough explains each step.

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

A **durable** record remains available after the application stops and starts again. A **transaction** groups changes that must become durable together. A successful **commit** accepts those changes as one unit. Chapter 10 examines the implications when two people try to make competing changes. After restart, a durable record of approval is useful to Priya. Maya still needs the database. The system therefore needs a durable description of the unfinished allocation too. Without one, an operator has to infer what should have happened from the visible status.

Move the interruption to the next boundary. The provider creates the resource, but its response is lost. A **timeout** means a caller stopped waiting for an answer. ServiceMind cannot tell from a timeout alone whether the allocation happened. Repeating the request could create another database. Alex needs an operation identity that lets him query the provider or reconcile the outcome.

These cases reveal two different responsibilities. The application must remember work that has been accepted, and it must recover uncertain external outcomes. Later chapters introduce the transaction and messaging mechanisms. We first establish the behaviour those mechanisms must support.

| Interruption | What the user needs | What the design must retain |
| --- | --- | --- |
| After submission | A way to find the case | Case identity and submitted information |
| After approval | A truthful pending status | Decision and unfinished allocation |
| After provider acceptance | Protection against a repeated allocation | Operation identity and reconciliation state |

## Understand how the example grows

The seven-day database gives us a manageable first journey. An onboarding request can later include repository access, collaboration tools, a development workspace and training. Some tasks can run independently. Others require prerequisites. Partial success raises questions about retrying, cancelling and reporting progress.

Artificial intelligence (AI) can assist interpretation. A **language model** generates an answer from text supplied to it and can make a plausible suggestion from an ambiguous ticket. The application must validate that suggestion and associate it with the text it analysed. An old suggestion arriving after an edit should leave the current review intact.

External contractors introduce evidence from outside the organisation. Daniel may need to demonstrate completed training without sharing an examination score. A **credential** contains assertions, called **claims**, about a subject. Its **issuer** attests to those assertions. Its **holder** presents the credential. A **digital signature** lets a verifier check integrity against a signing key under its trust policy. **Selective disclosure** lets the holder present selected issuer-protected claims. It can reduce the information ServiceMind collects. The digital trust chapters define the participants and verification steps before showing the implementation. The application still determines whether the evidence meets its policy and who may approve the resulting request.

Each extension adds a requirement to the same journey. We will introduce its mechanisms when we can explain the decision they serve.

## Exercise the reasoning

Consider a request for access to a source repository. The ticket says that the project lead agreed in chat.

Write down what the ticket establishes, what the project lead must confirm and what the repository provider must report. Then interrupt the process immediately after approval. Describe what the employee should see and what an operator needs to resume the work.

A workable answer identifies the requested repository and role as candidate terms, records a decision from an authorised reviewer, and treats granted access as a later provider outcome. The pending instruction must survive approval. If the provider times out, the operator needs to investigate the original attempt before granting access again.

Chapter 2 turns these observations into architectural requirements. We will examine how reliability, security and ease of change influence the design, and why improving one property can create work elsewhere.

[Book contents](../CONTENTS.md) · [Next chapter](02-understanding-the-forces-that-shape-software-architecture.md)
