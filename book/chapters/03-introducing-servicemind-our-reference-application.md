# Chapter 3. Introducing ServiceMind, our reference application

ServiceMind is a teaching application for requesting and approving development resources. This chapter introduces the executable that currently exists and then walks through one advisory operation. The larger workflow described in Chapters 1 and 2 is the design the book will build.

We will define the tools and request path before running them. The browser exercise does not require reading C# source. The source tour explains the responsibilities represented by each file, and the detailed implementation follows in Chapter 9.

## Read the lab as a controlled experiment

A **lab** is a deliberately limited environment in which we can vary one input and observe its effect. Here the caller identities are synthetic, meaning they are created for the exercise. Choosing manager in the page selects a fixture. It supplies no real proof that the person using the browser is a manager.

An **SDK**, or software development kit, supplies commands for building and running an application. The .NET SDK compiles the C# source. A **runtime** executes the compiled program. **Native ahead-of-time compilation**, or Native AOT, compiles the application into a native executable before execution. Chapter 34 explains that publishing process. We begin with the ordinary development command so the reader can inspect the full request path.

Keep three observations separate while using the page. Did the endpoint accept the input? Did the application permit this caller? Did the duration rule find the requested terms eligible? A different answer to any one produces a different result. None records a human approval or creates a database.

## Understand what runs on your computer

**.NET** supplies the tools, libraries and runtime for this application. The SDK's command-line tool, named dotnet, restores packages, compiles the source and starts the application. [The .NET SDK](https://learn.microsoft.com/en-us/dotnet/core/sdk)

A **project** groups source files and build settings. In this repository, ServiceMind.Eligibility.csproj describes the eligibility web application. A **package** is a versioned dependency obtained through the configured package source. The project references Sinew 1.0.0-rc.2 and targets .NET 10.

**ASP.NET Core** is the web framework used by this application. Its host starts a server and routes incoming requests to application code. A **process** is the running instance of that application. A **browser** acts as a client that sends requests and displays results. [ASP.NET Core server](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/?view=aspnetcore-10.0)

**HTTP** is the protocol used for the browser/server exchange. A request has an address, a method and, for this operation, a body containing data. A response has a status code and a body. An **endpoint** is the application route that accepts the request. This lab uses POST /lab/eligibility to ask its question.

## Understand the operation before calling it

A **query** asks for information. CheckEligibility asks whether recognised catalogue terms fit the duration rule. Its **handler** runs the calculation. A **dispatcher** connects the typed query to the handler and applies the configured checks around execution. Sinew provides that dispatch mechanism.

A **caller context** describes the actor invoking the operation. The lab has three synthetic, or simulated, callers: Employee, Manager and an assistant acting for a manager. The form lets you select them so you can observe access decisions reproducibly. A deployed application establishes identity through authentication.

A **policy** is a named access rule. Requests.Review permits the lab manager to invoke this query. The **business rule** then determines whether the requested duration is within seven days. Permission to ask and the answer to the question are separate decisions in this operation.

A **deterministic fixture** is a deliberately fixed implementation used to produce repeatable observations. Here, the parser recognises a narrow catalogue sentence with a numeric duration. It uses no language model. The word manual-review in its response means the text fell outside that fixture’s recognised pattern.

The endpoint uses HTTP 400 for its invalid-input branches, HTTP 403 for denied access and HTTP 200 for a completed advisory query. A 200 answer can still say outside-policy. The response body supplies that business meaning in status and reason fields.

## Check the prerequisites

The exercise needs a checkout of this repository, a terminal, a browser and the .NET 10 SDK. A **terminal** accepts commands and shows program output. The **repository root** is the directory containing README.md, global.json and the src directory. Run the chapter’s commands there.

Use `dotnet --version` in that directory to see the SDK selected for the project. If dotnet is unavailable or the selected SDK cannot build the .NET 10 project, resolve the SDK setup before continuing. The first run restores its package dependency and needs access to the configured package source. The existing published-binary checks have been verified on Windows x64; another target requires its own result record.

## Meet the example and its planned stages

ServiceMind is the reference application for a service desk where employees request development resources. Maya supplies the ticket, Priya reviews the terms and the onboarding assistant can propose an interpretation. The platform team fulfils approved work. Each participant can answer a different question about the same case.

The first runnable version fits in one .NET process. A browser form puts you in each caller's position, an ASP.NET Core endpoint accepts the ticket, Sinew dispatches a typed query and a plain C# rule evaluates a catalogue line. The caller selector supplies synthetic identities for the exercise. You can follow a real request through all four steps with the repository and the .NET 10 SDK.

## Start with an advisory decision

| Stage | What the reader investigates |
| --- | --- |
| Local eligibility lab | The same ticket produces different outcomes depending on who asks and what duration they request. |
| Durable request workflow | PostgreSQL, the proposed database engine, records the decision and its outgoing messages. RabbitMQ, the proposed message broker, delivers work and independent subscribers update their own records. |
| Assisted onboarding | A local model proposes terms. A contractor can present selected training evidence. Requests checks authority before anyone approves. |
| Deployment and measurement | The Azure track repeats the recovery scenarios. The Native AOT experiment measures the smaller eligibility host separately. Native AOT compiles the program to native code before it starts; the comparison build uses just-in-time (JIT) compilation during execution. |

Start with the local eligibility lab. The other rows describe the design the book develops. If the current page reports that a seven-day database is eligible, you can inspect the code that produced the answer. Saving an approved case and allocating a database belong to later milestones.

## Understand the running application

An **application programming interface**, or API, defines how other software asks for an operation and receives its result. The web framework's **Minimal API** style registers HTTP endpoints directly in the host.

An **entry adapter** translates input from outside the application. In this lab the Minimal API accepts a synthetic actor and ticket. It checks the payload, sets one caller in the request scope and sends a typed query. The actor selector represents a trusted adapter in the exercise. A deployed adapter would supply caller identity from authentication.

A **source generator** produces C# during compilation from declarations in the project. Sinew's generator finds handlers at build time. The application registers the generated module. At dispatch time the route associates the query with its handler and its declared access requirements. The duration rule runs only after access succeeds. Review [the endpoint](../../src/ServiceMind.Eligibility/Program.cs) alongside [the query and handler](../../src/ServiceMind.Eligibility/Features/CheckEligibility.cs).

## Follow the request

```mermaid
sequenceDiagram
    participant A as Browser
    participant B as Minimal API
    participant C as Sinew dispatcher
    participant H as EligibilityHandler
    participant D as Duration policy
    A->>B: POST actor and ticket
    B->>C: Set caller and dispatch CheckEligibility
    alt Agent caller
    C-->>B: Denied by caller kind
    else Employee caller
    C-->>B: Denied by reviewer policy
    else Manager caller
    C->>H: Invoke authorised query
    H->>D: Evaluate catalogue line
    D-->>H: Advisory eligibility result
    H-->>C: Decision
    C-->>B: Successful query result
    end
    B-->>A: HTTP status and decision
```

*Figure 3.1. The agent is denied by caller kind, the employee by policy, and the manager reaches the same duration rule.*

## Run the first experiment

Follow the prerequisites above. The address 127.0.0.1 is loopback, meaning this computer. The port number 5080 selects the listening application. Keep the terminal running while using the form. The separate Native AOT exercise requires its compiler prerequisites. [Lab setup and verification](../../guide/01-onboarding-eligibility.md)

1. **Start the lab.** From the repository root with the .NET 10 SDK, run `dotnet run --project src/ServiceMind.Eligibility`. Open <http://127.0.0.1:5080>. You should see the actor selector and a prefilled seven-day request.

2. **Try the assistant.** Submit the prefilled ticket as the assistant acting for a manager. Expect HTTP 403 with `caller-kind-not-allowed`. The caller is still an agent because `ActingFor` does not convert the caller kind.

3. **Try the employee.** Submit the same text as the employee. Expect HTTP 403 with `policy-denied`. A user reaches the reviewer policy, which checks the synthetic user ID.

4. **Try the manager.** Submit the same text as the manager. Expect HTTP 200 and `eligible`. Change seven days to eight and expect `outside-policy`. The query succeeded in both cases. Its business answer changed.

5. **Try text outside the fixture.** Append a claim of approval to the original ticket. Expect `manual-review`. The lab uses a narrow text pattern and records no approval. Keep the server running for the PowerShell request below.

### Read the response like a developer

The lab constructs three principal response categories. HTTP 400 represents the input-validation branches it handles. HTTP 403 represents denied access. HTTP 200 carries the advisory answer from a successful query. The body has status and reason fields. A 200 outside-policy response tells you the query ran and returned an unfavourable answer.

The difference is visible on the wire. The first two requests carry the same ticket. The third carries the same actor as the successful manager request but changes the duration.

| Observed response | Decision point | What to inspect next |
| --- | --- | --- |
| HTTP 403, `caller-kind-not-allowed` | Declared caller kinds | The access declaration on `CheckEligibility` |
| HTTP 403, `policy-denied` | Named reviewer policy | The synthetic reviewer in `LabPolicies` |
| HTTP 200, `outside-policy` | The duration rule | The catalogue limit in `RequestPolicy` |

When debugging, reproduce the same inputs before changing a rule. A response from the handler and a response from the dispatcher come from different responsibilities. If you change the duration to fix a caller denial, the handler will still never receive the query.

## Follow one response back to its source

Keep the browser open on the manager’s eight-day result. Assume another developer reports “The API returned success for a request it should have refused.” Before changing the code, reproduce the response and ask what operation actually succeeded. The reviewer was permitted to ask a question. The catalogue rule answered it and supplied an unfavourable verdict. Returning that verdict is precisely how this operation succeeds.

Open the source files in execution order. The endpoint is a translation boundary. It reads a body, checks the lab input, establishes a caller and dispatches a typed query. The handler knows the ticket text. It can calculate an advisory result without knowing which HTTP response will carry it. The host converts the result back into an HTTP response. [Endpoint](../../src/ServiceMind.Eligibility/Program.cs) · [Query and handler](../../src/ServiceMind.Eligibility/Features/CheckEligibility.cs) · [Catalogue rule](../../src/ServiceMind.Eligibility/Core/RequestPolicy.cs)

```mermaid
flowchart TB
    Endpoint[HTTP input] --> Shape{Usable actor and ticket?}
    Shape -->|No| Invalid[400 invalid]
    Shape -->|Yes| Access{Caller and reviewer checks pass?}
    Access -->|No| Denied[403 denied]
    Access -->|Yes| Rule[Evaluate catalogue line]
    Rule --> Answer[200 with advisory decision]
```

*Figure 3.2. Input shape, route access and eligibility are successive checks. Reading the status and reason together identifies which check produced the response.*

### Reproduce the browser result from PowerShell

This optional exercise uses PowerShell. You can complete the main experiment in the browser if PowerShell is unavailable. In the commands below, $ticket names a value containing the actor and ticket fields, @{ ... } constructs that value, ConvertTo-Json produces the request body and Invoke-WebRequest sends it. The response exposes the status and body as properties.

**JSON** is a text format for representing named values. For this request the body contains actor and ticket. It is the same information the browser sends through the form.

With the development server running, open a second terminal. Send the same JSON that the browser sends. This makes the contract visible independently of the form.

```powershell
$ticket = @{ actor = 'manager'; ticket = 'Development database for 8 days' }
$response = Invoke-WebRequest -Method Post -Uri 'http://127.0.0.1:5080/lab/eligibility' -ContentType 'application/json' -Body ($ticket | ConvertTo-Json)
$response.StatusCode
$response.Content
```

Expect status 200 and a body whose status field is `outside-policy`. Change the digit to 7 and repeat both the assignment and the request. The result becomes `eligible`. Then spell out “seven”. The example parser expects digits and sends the text for manual review. This third input matters when evaluating a language model later. The human intent stayed the same while the fixture’s ability to recognise it changed. The seven-day limit did not change.

A local model could improve recognition of that wording. It would add model files, a runner, an inference contract and a failure path. For an experiment about access checks, every one of those components is an unnecessary variable. The deterministic fixture lets two developers reproduce the agent denial with identical inputs on different machines. The inference chapter will use labelled paraphrases to ask a different question.

### Diagnose surprises in the first run

| Symptom | First observation | Interpretation |
| --- | --- | --- |
| Connection refused | Check the listening address printed by the host and whether the process is running. | The request has yet to reach any policy. |
| All manager cases get manual review | Inspect the exact ticket sent over HTTP, including extra sentences. | The input fell outside the deliberately narrow catalogue fixture. |
| An employee gets 403 for seven days | Repeat as the manager with exactly the same text. | A permitted duration still requires access to the review query. |
| Refresh clears the previous result | Repeat the same input and compare the returned body. | The current endpoint computes an advisory answer. Durable submission is a later slice. |

To finish the tour, explain the eight-day response to the developer who filed the report. A useful answer identifies the operation, the actor who invoked it and the rule that supplied the result. That explanation still holds if the result is later displayed in a CLI or served by the Native AOT executable.

## Exercise and expected evidence

Open the browser network panel and compare the bodies from the two HTTP 403 responses. Then compare those denials with the manager's HTTP 200 and ineligible result. You should be able to point to the decision layer from the response alone.

The [lab verification record](../../guide/01-onboarding-eligibility.md) describes the ten HTTP checks for the published Windows x64 builds. They exercise the running executables and compare their decision bodies.

When you have finished, stop the server with Ctrl+C. The exercise creates no durable case. To repeat it, start the process and submit the same actor and ticket.

## Carry the decision forward

Chapter 4 uses the local application as the starting point for choosing where those capabilities should run and when to split a worker.

[Book contents](../CONTENTS.md) · [Previous · 2. Understanding the forces that shape software architecture](02-understanding-the-forces-that-shape-software-architecture.md) · [Next · 4. Choosing an architecture for a greenfield .NET application](04-choosing-an-architecture-for-a-greenfield-dotnet-application.md)
