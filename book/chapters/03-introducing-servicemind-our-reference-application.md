# Chapter 3. Introducing ServiceMind, our reference application

Use the lab's exact catalogue line `Development database for 7 days`, a narrow extract from Maya's larger request. Submit it first as an employee and then as a manager. The first attempt is refused. The second tells you that seven days fits the company rule. Try again as the manager, this time asking for eight days. The application answers the question and tells you that the requested duration exceeds the limit.

These three results expose two decisions that are easy to confuse in a larger workflow. One decides who may ask. The other determines whether the terms meet a rule. By the end of the exercise, you can trace which part of the application makes each decision.

A **lab** is a controlled exercise. The three caller identities here are synthetic, which means they are created for the exercise. Selecting **Manager** in the form selects one of those identities. The result is an advisory answer about eligibility. A recorded approval and a created database are separate outcomes.

## Understand what runs on your computer

**.NET** supplies the tools and libraries used to build the application. The **.NET software development kit**, or SDK, includes the `dotnet` command. It downloads the project's dependencies, builds the C# code and starts the application. The **runtime** executes the built code. [The .NET SDK](https://learn.microsoft.com/en-us/dotnet/core/sdk)

A **project** groups source files and build settings. In this repository, ServiceMind.Eligibility.csproj describes the eligibility web application. A **package** is a versioned dependency obtained through the configured package source. The project uses .NET 10 and Sinew 1.0.0. Sinew is a .NET library that connects an operation to the code that carries it out.

**ASP.NET Core** is the web framework used by this application. Its host starts a server and routes incoming requests to application code. A **process** is the running instance of that application. A **browser** acts as a client that sends requests and displays results. [ASP.NET Core server](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/?view=aspnetcore-10.0)

**HTTP** is the protocol used for the browser/server exchange. A request has an address, a method and, for this operation, a body containing data. A response has a status code and a body. An **endpoint** is the application route that accepts the request. This lab uses POST /lab/eligibility to ask its question. An **application programming interface**, or **API**, is the contract another program uses to call the application. This endpoint is one part of that API.

## Understand the operation before calling it

A **query** asks for information. CheckEligibility asks whether recognised catalogue terms fit the duration rule. Its **handler** runs the calculation. A **dispatcher** connects the typed query to the handler and applies the configured checks around execution. Sinew provides that dispatch mechanism.

A **caller context** describes the actor invoking the operation. The lab has three synthetic, or simulated, callers: Employee, Manager and an assistant acting for a manager. The form lets you select them so you can observe access decisions reproducibly. A deployed application establishes identity through authentication.

Chapter 1 described a policy as the rules used for one decision. An **access policy** is the policy that decides who may invoke an operation. Requests.Review is one: it permits the lab manager to invoke this query. The business rule then determines whether the requested duration is within seven days. Permission to ask and the answer to the question are separate decisions in this operation.

A **deterministic fixture** is a deliberately fixed implementation used to produce repeatable observations. Here, the parser recognises a narrow catalogue sentence with a numeric duration. It uses no language model. The word manual-review in its response means the text fell outside that fixture’s recognised pattern.

## Check the prerequisites

Download a copy of the ServiceMind source, then open a terminal in that directory. You also need a browser and the .NET 10 SDK. [ServiceMind companion source](https://github.com/thomas-tran/modern-dotnet-architecture) A **terminal** accepts commands and shows program output. The **repository root** is the directory containing README.md, global.json and the src directory. Run the chapter’s commands there.

Use `dotnet --version` in that directory to see the SDK selected for the project. If dotnet is unavailable or the selected SDK cannot build the .NET 10 project, resolve the SDK setup before continuing. The first run restores its package dependency and needs access to the configured package source. The existing published-binary checks have been verified on Windows x64; another target requires its own result record.

## Follow the request

Read Figure 3.1 as three possible replies to one call. The frame labelled **alt** introduces alternatives and **else** marks another possible branch. Follow one arrow back to the browser, then read its status and reason together. An eight-day request from a manager takes the completed-query branch even though the duration exceeds policy.

```mermaid
sequenceDiagram
    accTitle: Figure 3.1
    accDescr: The browser sends a synthetic actor and a ticket to eligibility. It receives 403 for denied access, 400 for invalid input, or 200 with one of three advisory verdicts. The browser displays the reason with the status.
    participant B as Browser
    participant E as Eligibility endpoint
    B->>E: Selected synthetic actor and ticket
    alt Access refused
        E-->>B: 403 with classified denial reason
    else Query completed
        E-->>B: 200 with eligible or outside-policy or manual-review
    else Input invalid
        E-->>B: 400 with invalid-input reason
    end
    B->>B: Display status and reason together
```

*Figure 3.1. The browser contract distinguishes access, input and business answers. Chapter 9 locates those decisions inside the implementation.*

## Run the first experiment

Follow the prerequisites above. The address 127.0.0.1 is loopback, meaning this computer. The port number 5080 selects the listening application. Keep the terminal running while using the form. Chapter 34 introduces the separate native-compilation exercise and its compiler prerequisites. [Lab setup and verification](../../guide/01-onboarding-eligibility.md)

If port 5080 is already occupied, start the same host with `dotnet run --project src/ServiceMind.Eligibility -- --urls http://127.0.0.1:5090`. Use that address for the browser and subsequent HTTP commands. A connection failure before the host starts is not a caller-policy denial.

1. **Start the lab.** From the repository root with the .NET 10 SDK, run `dotnet run --project src/ServiceMind.Eligibility`. Open <http://127.0.0.1:5080>. You should see the actor selector and a prefilled seven-day request.

2. **Try the assistant.** Submit the prefilled ticket as the assistant acting for a manager. Expect HTTP 403 with `caller-kind-not-allowed`. The caller is still an agent because `ActingFor` does not convert the caller kind.

3. **Try the employee.** Submit the same text as the employee. Expect HTTP 403 with `policy-denied`. A user reaches the reviewer policy, which checks the synthetic user ID.

4. **Try the manager.** Submit the same text as the manager. Expect HTTP 200 and `eligible`. Change seven days to eight and expect `outside-policy`. The query succeeded in both cases. Its business answer changed.

5. **Try text outside the fixture.** Append a claim of approval to the original ticket. Expect `manual-review`. The lab uses a narrow text pattern and records no approval. Keep the server running for the PowerShell request below.

### Read the response like a developer

The lab constructs three response categories. HTTP 400 represents the input-validation branches it handles. HTTP 403 represents denied access. HTTP 200 carries the advisory answer from a successful query. The body has status and reason fields. A 200 outside-policy response tells you the query ran and returned an unfavourable answer.

Compare the assistant and employee denials with the manager's eight-day answer. Their status and reason identify different boundaries even though the original ticket was the same.

```mermaid
flowchart TB
    accTitle: Figure 3.2
    accDescr: Start with the HTTP status. For 400, correct the input. For 403, read the denial reason. For 200, inspect the verdict to distinguish an eligible request, a recognised request outside policy and a ticket needing manual review.
    Response[Read HTTP status and body] --> OK[200: inspect business verdict]
    Response --> Denied[403: inspect denial reason]
    Response --> Invalid[400: correct input]
    OK --> Eligible[eligible: within catalogue rule]
    OK --> Outside[outside-policy: recognised but too long]
    OK --> Manual[manual-review: fixture cannot interpret]
    class Denied refused
```

*Figure 3.2. A completed query can return three business answers. Reading the body prevents HTTP success from being mistaken for approval.*

When debugging, reproduce the same inputs before changing a rule. A response from the handler and a response from the dispatcher come from different responsibilities. If you change the duration to fix a caller denial, the handler will still never receive the query.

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

To finish the tour, explain the eight-day response to the developer who filed the report. A useful answer identifies the operation, the actor who invoked it and the rule that supplied the result. That explanation also holds if a different interface displays the same operation's result.

## Exercise and expected evidence

Open the browser network panel and compare the bodies from the two HTTP 403 responses. Then compare those denials with the manager's HTTP 200 and `outside-policy` result for eight days. You should be able to point to the decision layer from the response alone.

The [lab verification record](../../guide/01-onboarding-eligibility.md) describes the ten HTTP checks for the published Windows x64 builds. They exercise the running executables and compare their decision bodies.

When you have finished, stop the server with Ctrl+C. The exercise creates no durable case. To repeat it, start the process and submit the same actor and ticket.

## Run, expect, break

**Run.** Start the host from the repository root as in step 1 of the first experiment. From a second PowerShell 7 terminal in any directory, send the manager's eight-day request. `-SkipHttpErrorCheck` makes Invoke-WebRequest return a 403 response as data instead of raising an error.

```powershell
$body = @{ actor = 'manager'; ticket = 'Development database for 8 days' } | ConvertTo-Json
Invoke-WebRequest -Method Post -Uri 'http://127.0.0.1:5080/lab/eligibility' -ContentType 'application/json' -Body $body -SkipHttpErrorCheck | Select-Object StatusCode, Content
```

**Expect.** A completed query with an unfavourable business answer, as in the PowerShell exercise above:

```text
StatusCode Content
---------- -------
       200 {"status":"outside-policy","reason":"Development databases are limited to seven days."}
```

**Break.** In the first line, change `actor = 'manager'` to `actor = 'employee'`, keep the eight days and run both lines again. The row becomes `403 {"status":"denied","reason":"policy-denied"}`. The employee never learns that eight days exceeds the limit, because the dispatcher refused the caller before the handler could apply the duration rule. Stop the host with Ctrl+C when you have finished.

## Carry the decision forward

Suppose Maya asks for a case number after the manager sees “eligible”. Look again at the response body. It gives a status and a reason. There is no saved request for Priya to open tomorrow. That is a useful limit to discover in a five-minute lab. To give Maya a case number with a meaning that survives restart, Alex now has to choose who saves it and who may change it. Those are the first two design decisions in Chapter 4.

[Book contents](../CONTENTS.md) · [Previous chapter](02-understanding-the-forces-that-shape-software-architecture.md) · [Next chapter](04-choosing-an-architecture-for-a-greenfield-dotnet-application.md)
