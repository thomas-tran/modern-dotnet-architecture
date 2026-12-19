# Chapter 2. Introducing ServiceMind, our reference application

This chapter's **lab** is a controlled exercise. In it you submit one catalogue line, `Development database for 7 days`, a narrow extract from Maya's larger request, as three different callers. The assistant and the employee are refused. The manager learns that seven days fits the company rule, and that eight days exceeds the limit.

These results expose two decisions that are easy to confuse in a larger workflow. One decides who may run this check. The other determines whether the terms meet a rule. By the end of the exercise, you can trace which part of the application makes each decision.

The three caller identities here are synthetic, which means they are created for the exercise. Selecting **Manager** in the form selects one of those identities. The result is an advisory answer about eligibility. The check belongs to the reviewer, so the employee is refused even though employees may request a database. Maya submits her own request in Chapter 5. A recorded approval and a created database are separate outcomes.

## Understand what runs on your computer

The lab is an ASP.NET Core web application in `src/ServiceMind.Eligibility`. The `dotnet` command from the .NET 10 SDK builds and starts it. Its one package dependency is Sinew 1.0.0, a .NET library that connects an operation to the code that carries it out. Chapter 8 compares Sinew with alternatives such as MediatR and Wolverine. [The .NET SDK](https://learn.microsoft.com/en-us/dotnet/core/sdk)

The ASP.NET Core host starts a web server and routes incoming requests to application code. A **process** is the running instance of that application. The browser sends an HTTP request with a method, an address and a body, and the response returns a status code and a body. An **endpoint** is the application route that accepts the request. This lab sends `POST /lab/eligibility` to ask its question. [ASP.NET Core server](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/?view=aspnetcore-10.0)

## Understand the operation before calling it

A **query** asks for information. `CheckEligibility` asks whether recognised catalogue terms fit the duration rule. Its **handler** runs the calculation. A **dispatcher** connects the typed query to the handler and applies the configured checks around execution. Sinew provides that dispatch mechanism.

A **caller context** describes the actor invoking the operation. The lab has three synthetic callers: Employee, Manager and an assistant acting for a manager. The form lets you select them so you can observe access decisions reproducibly. A deployed application establishes identity through authentication.

Chapter 1 described a policy as the rules used for one decision. An **access policy** is the policy that decides who may invoke an operation. `Requests.Review` is one: it permits the lab manager to invoke this query. The business rule then determines whether the requested duration is within seven days. Permission to run the check and the answer it gives are separate decisions in this operation.

A **deterministic fixture** is a deliberately fixed implementation used to produce repeatable observations. Here, the parser recognises a narrow catalogue sentence with a numeric duration. It uses no language model. The word `manual-review` in its response means the text fell outside that fixture’s recognised pattern.

## Check the prerequisites

Clone or download the [ServiceMind companion source](../../README.md), then open a terminal in its root directory. You also need a browser and the .NET 10 SDK. A **terminal** accepts commands and shows program output. The **repository root** is the directory containing `README.md`, `global.json` and the `src` directory. Run the chapter’s commands there.

Use `dotnet --version` in that directory to see the SDK selected for the project. If dotnet is unavailable or the selected SDK cannot build the .NET 10 project, resolve the SDK setup before continuing. The first run restores its package dependency and needs access to the configured package source. The lab runs wherever the .NET 10 SDK runs. Chapter 32 publishes it as a native executable.

## Follow the request

Read Figure 2.1 as three possible replies to one call. The frame labelled **alt** introduces alternatives and **else** marks another possible branch. Follow one arrow back to the browser, then read its status and reason together. An eight-day request from a manager takes the completed-query branch even though the duration exceeds policy.

```mermaid
sequenceDiagram
    accTitle: Figure 2.1
    accDescr: The browser sends a synthetic actor and a ticket to the eligibility endpoint. It receives 400 for invalid input, 403 for denied access, or 200 with one of three advisory verdicts. The browser displays the reason with the status.
    participant B as Browser
    participant E as Eligibility endpoint
    B->>E: Selected synthetic actor and ticket
    alt Input invalid
        E-->>B: 400 with invalid-input reason
    else Access refused
        E-->>B: 403 with classified denial reason
    else Query completed
        E-->>B: 200 with eligible or outside-policy or manual-review
    end
    B->>B: Display status and reason together
```

*Figure 2.1. The browser contract distinguishes access, input and business answers. Chapter 8 locates those decisions inside the implementation.*

## Run the first experiment

The address 127.0.0.1 is loopback, meaning this computer. The port number 5080 selects the listening application. Keep the terminal running while using the form. [Run the eligibility lab](../../guide/01-onboarding-eligibility.md) collects these steps and their expected results in one table.

1. **Start the lab.** From the repository root with the .NET 10 SDK, run `dotnet run --project src/ServiceMind.Eligibility`. Open <http://127.0.0.1:5080>. You should see the actor selector and a prefilled seven-day request.

   If port 5080 is already occupied, start the same host with `dotnet run --project src/ServiceMind.Eligibility -- --urls http://127.0.0.1:5090`, and use that address for the browser and the HTTP commands that follow. A connection failure before the host starts is not a caller-policy denial.

2. **Try the assistant.** Submit the prefilled ticket as the assistant acting for a manager. Expect HTTP 403 with `caller-kind-not-allowed`. The caller is still an agent because `ActingFor` does not convert the caller kind.

3. **Try the employee.** Submit the same text as the employee. Expect HTTP 403 with `policy-denied`. A user reaches the reviewer policy, which checks the synthetic user ID.

4. **Try the manager.** Submit the same text as the manager. Expect HTTP 200 and `eligible`. Change seven days to eight and expect `outside-policy`. The query succeeded in both cases. Its business answer changed.

5. **Try text outside the fixture.** Append a claim of approval to the original ticket. Expect `manual-review`. The lab uses a narrow text pattern and records no approval. Keep the server running for the PowerShell request below.

### Read the response like a developer

The lab constructs three response categories. HTTP 400 represents the input-validation branches it handles. HTTP 403 represents denied access. HTTP 200 carries the advisory answer from a successful query. The body has `status` and `reason` fields. A 200 `outside-policy` response tells you the query ran and returned an unfavourable answer.

Compare the assistant and employee denials with the manager's eight-day answer. Their status and reason identify different boundaries even though the original ticket was the same. Figure 2.2 shows the order in which to read a response.

```mermaid
flowchart TB
    accTitle: Figure 2.2
    accDescr: Start with the HTTP status. For 400, correct the input. For 403, read the denial reason. For 200, inspect the verdict to distinguish an eligible request, a recognised request outside policy and a ticket needing manual review.
    Response[Read HTTP status and body] --> OK[200: inspect business verdict]
    Response --> Denied[403: inspect denial reason]
    Response --> Invalid[400: correct input]
    OK --> Eligible[eligible: within catalogue rule]
    OK --> Outside[outside-policy: recognised but too long]
    OK --> Manual[manual-review: fixture cannot interpret]
    class Denied refused
```

*Figure 2.2. A completed query can return three business answers. Reading the body prevents HTTP success from being mistaken for approval.*

When debugging, reproduce the same inputs before changing a rule. A response from the handler and a response from the dispatcher come from different responsibilities. If you change the duration to fix a caller denial, the handler will still never receive the query.

### Reproduce the browser result from PowerShell

This optional exercise uses PowerShell. You can complete the main experiment in the browser if PowerShell is unavailable. In the commands below, `@{ ... }` builds a value with `actor` and `ticket` fields, stored in `$request`. `ConvertTo-Json` turns it into the request body, and `Invoke-WebRequest` sends it. The response exposes the status and body as properties.

**JSON** is a text format for representing named values. For this request the body contains actor and ticket. It is the same information the browser sends through the form.

With the development server running, open a second terminal. Send the same JSON that the browser sends. This makes the contract visible independently of the form.

```powershell
$request = @{ actor = 'manager'; ticket = 'Development database for 8 days' }
$response = Invoke-WebRequest -Method Post -Uri 'http://127.0.0.1:5080/lab/eligibility' -ContentType 'application/json' -Body ($request | ConvertTo-Json)
$response.StatusCode
$response.Content
```

Expect status 200 and a body whose status field is `outside-policy`. Change the digit to 7 and repeat both the assignment and the request. The result becomes `eligible`. Then spell out “seven”. The example parser expects digits and sends the text for manual review. This third input matters when evaluating a language model later. The intent stayed the same, but the wording moved outside the pattern the fixture recognises. The seven-day limit did not change.

A local model could improve recognition of that wording. It would add model files, a runner, an inference contract and a failure path. For an experiment about access checks, every one of those components is an unnecessary variable. The deterministic fixture lets two developers reproduce the `eligible`, `outside-policy` and `manual-review` answers with identical inputs on different machines. Chapter 16 uses labelled synthetic inputs to ask a different question.

### Diagnose surprises in the first run

| Symptom | First observation | Interpretation |
| --- | --- | --- |
| Connection refused | Check the listening address printed by the host and whether the process is running. | The request has not reached any policy. |
| All manager cases get manual review | Inspect the exact ticket sent over HTTP, including extra sentences. | The input fell outside the deliberately narrow catalogue fixture. |
| An employee gets 403 for seven days | Repeat as the manager with exactly the same text. | A permitted duration still requires access to the review query. |
| Refresh clears the previous result | Repeat the same input and compare the returned body. | This endpoint computes only an advisory answer. Chapter 5 adds durable submission. |

To finish the tour, write the explanation you would give a colleague who reports that the manager's eight-day request failed. A useful answer identifies the operation, the actor who invoked it and the rule that supplied the result. That explanation also holds if a different interface displays the same operation's result.

## Exercise and expected evidence

Open the browser network panel and compare the bodies from the two HTTP 403 responses. Then compare those denials with the manager's HTTP 200 and `outside-policy` result for eight days. From the response alone, you should be able to say which part decided: the dispatcher or the handler.

Chapter 32 runs ten HTTP checks like these against published executables and compares their decision bodies.

The exercise creates no durable case. Restarting the host forgets every answer, and submitting the same actor and ticket again gives the same result. Keep the host running for the final exercise.

## Run, expect, break

**Run.** Keep the host running, or start it again from the repository root as in step 1 of the first experiment. From a second PowerShell 7 terminal in any directory, send the manager's eight-day request. `-SkipHttpErrorCheck` makes `Invoke-WebRequest` return a 403 response as data instead of raising an error.

```powershell
$body = @{ actor = 'manager'; ticket = 'Development database for 8 days' } | ConvertTo-Json
Invoke-WebRequest -Method Post -Uri 'http://127.0.0.1:5080/lab/eligibility' -ContentType 'application/json' -Body $body -SkipHttpErrorCheck | Select-Object StatusCode, Content
```

**Expect.** A completed query with an unfavourable business answer, the same one step 4 showed in the browser:

```text
StatusCode Content
---------- -------
       200 {"status":"outside-policy","reason":"Development databases are limited to seven days."}
```

In a terminal narrower than this row, PowerShell shortens the body with an ellipsis. Widen the window, or append `| Format-List` to see the whole body.

**Break.** In the first line, change `actor = 'manager'` to `actor = 'employee'`, keep the eight days and run both lines again. The row becomes `403 {"status":"denied","reason":"policy-denied"}`. The employee never learns that eight days exceeds the limit, because the dispatcher refused the caller before the handler could apply the duration rule. Stop the host with Ctrl+C when you have finished.

## Carry the decision forward

Suppose Maya asks for a case number after the manager sees “eligible”. Look again at the response body. It gives a status and a reason. There is no saved request for Priya to open tomorrow. That is a useful limit to discover in a five-minute lab. To give Maya a case number with a meaning that survives restart, Alex must first decide how to organise the code and which parts of ServiceMind run together. Chapter 3, *Choosing an architecture for a greenfield .NET application*, separates those two decisions.

[Book contents](../CONTENTS.md) · [Previous chapter](01-the-architecture-behind-a-simple-request.md) · [Next chapter](03-choosing-an-architecture-for-a-greenfield-dotnet-application.md)
