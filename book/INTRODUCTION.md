# Introduction

> “I need a development database for seven days. My manager already approved it.”

The first sentence gives a service desk something to work with. It can search its catalogue, recognise a development database and check whether seven days is allowed. The second sentence raises a question the ticket itself cannot answer. Who made the decision, and which terms did they see?

Suppose the manager later approves through the application. The decision reaches PostgreSQL just as the message broker goes offline. What should the employee see? If the database records an approval, the employee should be able to see it. If nothing has been provisioned, the application should say that too. The system now owes someone work. A developer who restarts it tomorrow should be able to find out what that work is.

This book follows that request through ServiceMind, an open-source reference application for .NET developers and solution architects. We start with one local eligibility check. As the request acquires a history, an approver, independent consumers and an external provider, we make each new boundary explicit. Eventually a small language model helps read the ticket, a contractor presents evidence from an outside issuer and an operator repeats the failure exercises in Azure.

## What you will learn

By the end of the book, you should be able to explain a design in terms another developer can test.

- Given a new feature, identify where its HTTP contract, rules and data changes belong. Follow a vertical slice without losing sight of the business rules shared with other slices.
- Tell which operations need an immediate answer and which can finish later. Set a transaction boundary, describe what a commit guarantees and account for retries on each side.
- Integrate a model as a source of proposed intent. Decide which information an agent may read, which operations it may ask for and where a human decision is required.
- Decide when to accept a claim from an outside organisation. Explain how selective disclosure affects the data the application receives and how eligibility relates to approval.
- Move the workload from a laptop to Azure. Verify the behaviour of the real services and measure what changes when a small .NET host is published with Native AOT.

The opening chapters introduce the application vocabulary, architectural concepts and diagram notation before using them. Chapter 3 explains the tools and commands for the local exercise. Later chapters state programming and tool prerequisites beside their examples, explain the role of displayed code and identify supplementary material where a full language tutorial is outside the chapter's scope. Each new messaging, AI, identity and deployment concept is defined before its implementation.

## How the book develops

The first two parts build the application from its use cases. A request is initially a string to review. Once it becomes a saved record, a second request can change the same data. We need to describe whose change wins, what a manager reviewed and why the server rejects a stale decision. Vertical slices help a developer find the code for that behaviour. Dependency boundaries help keep the approval rule clear and testable.

The third part gives an approval a durable consequence. We draw the transaction, interrupt the broker, redeliver a message and observe the local effects. Then we move one provider reply past a cancellation deadline. The diagrams in this part show both successful execution and the places where a single action becomes several attempts.

Parts IV and V bring in local AI and external training credentials. We define how to compare a deterministic rules baseline and small models against the same examples. An optional contractor exercise uses SD-JWT to disclose selected training claims. The application still has to associate those claims with the signed-in contractor and evaluate the request using its own rules.

Parts VI and VII map the workflow to Azure and define its qualification and performance experiments. The proposed workload tests measure recovery and completed operations. The existing JIT and Native AOT checks establish behavioural parity for a much smaller API. Runtime performance remains a separate measurement. The two experiments answer different questions. Part VIII revisits the deployment decision and transfers the design to another domain. See the [annotated contents](CONTENTS.md) for the full sequence.

## Choose a path through the book

| If you are here to… | Start with… |
| --- | --- |
| Build a greenfield .NET application | Chapter 1 and the local lab. Continue through the first three parts before selecting integrations. |
| Review an architecture | Read the chapters on business ownership, approval revisions, atomic messaging and late replies. Follow each figure to its acceptance scenario. |
| Add a model or an agent to an existing system | Begin with Chapter 1 and the approval rules. Then use the model-evaluation and bounded-tool chapters. |
| Prepare a workload for Azure | Start with the local failure exercises. Use the Azure chapters to confirm which guarantees still hold with real identities, hosting and messaging. |

## Read the diagrams and run the examples

Use the [reading guide](READING-GUIDE.md) for figure conventions, the recurring example identities and the boundary between executed lessons and design walkthroughs. The [glossary](GLOSSARY.md) provides short definitions and links to the chapters that develop them.


Each figure has a question. A context diagram names the people and systems involved. A dependency diagram shows which code can reference which other code. A sequence diagram follows a particular execution, and a state diagram shows the legal outcomes of competing actions. The caption identifies the view so that an arrow cannot be mistaken for both a code reference and a network call.

The companion material records what you can reproduce, which packages and runtime it used and where the evidence stops. The [eligibility lab](../guide/01-onboarding-eligibility.md) already runs on Windows x64 as a regular .NET executable and as Native AOT. Later workflow figures describe planned behaviour until their exercises are verified. The roadmap tracks that difference. [Implementation roadmap](../ROADMAP.md)

## Scope and notices

ServiceMind uses fictional organisations, synthetic tickets, simulated identities and disposable credentials. Keep real personnel records and secrets out of the exercises. Use the local lab on loopback. Review security, privacy, costs and operational obligations before adapting a design or provisioning a cloud sandbox. The examples describe their tested conditions and provide no assurance of production readiness or fitness for a particular workload.

This is an independent publication. References to Microsoft, Azure, Sinew and OpenWallet Foundation projects identify technologies or sources. Their inclusion does not imply endorsement. The companion repository carries the [Apache 2.0 licence](../LICENSE). The publication details and manuscript rights will be confirmed before distribution.

[Continue to Chapter 1 · The architecture behind a simple request](chapters/01-the-architecture-behind-a-simple-request.md)
