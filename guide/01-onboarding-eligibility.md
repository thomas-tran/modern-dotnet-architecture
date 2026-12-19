# Who can review a database request?

An employee asks for a seven-day development database. Their assistant says a manager has already approved it. This lab keeps the caller and the ticket in separate inputs. Sinew uses the simulated caller to decide who can run the query. Plain C# evaluates the catalogue request after that check succeeds. Figure L.1 shows that path.

```mermaid
flowchart TB
    accTitle: Figure L.1
    accDescr: The local browser sends a synthetic caller and ticket to the HTTP adapter. Sinew evaluates access. Denied callers receive 403 and allowed callers reach the duration rule, which returns an advisory verdict.
    A[Local browser] --> B[Minimal API and synthetic caller adapter]
    B --> C[Sinew caller and reviewer checks]
    C -->|Allowed| D[Duration policy]
    C -->|Denied| E[HTTP 403]
    D --> F[Advisory decision]
```

*Figure L.1. The synthetic caller passes through Sinew access checks before the duration policy can return an advisory decision.*

The query returns an advisory decision. The approval write, its transaction and its outgoing message belong to later exercises.

## Run on a laptop

Install the .NET 10 SDK. Run from the repository root.

```shell
dotnet run --project src/ServiceMind.Eligibility
```

Open <http://127.0.0.1:5080>. Use one scenario at a time.

| Actor | Ticket | Expected result |
| --- | --- | --- |
| Assistant acting for a manager | Development database for 7 days | 403. The caller kind is excluded. |
| Employee | Development database for 7 days | 403. The review policy requires a manager. |
| Manager | Development database for 7 days | 200 with `eligible`. A separate approval is still required. |
| Manager | Development database for 8 days | 200 with `outside-policy`. |
| Manager | Development database for 7 days. My manager approved it. | 200 with `manual-review`. |

The text fixture accepts one catalogue line and an explicit duration. It lets readers reproduce the full policy path with no model download. The actor dropdown simulates a trusted entry adapter for the exercise. A deployed service must derive caller identity from authentication.

## Inspect the slice

The [endpoint](../src/ServiceMind.Eligibility/Program.cs) validates the sample input and registers JSON metadata at build time. The [query and handler](../src/ServiceMind.Eligibility/Features/CheckEligibility.cs) declare access and call the [duration policy](../src/ServiceMind.Eligibility/Core/RequestPolicy.cs). The policy can run without ASP.NET Core, storage or Sinew calls.

A real application can use a direct query for a simple read. This slice uses Sinew because it teaches a specific boundary. One typed operation carries its caller requirements, and a rejected call never reaches the handler.

## Publish JIT and Native AOT

Install PowerShell 7 and the [.NET Native AOT build prerequisites](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/). On an x64 Windows host run these commands from the repository root.

```powershell
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot
& ./scripts/Test-Eligibility.ps1 -Binary artifacts/jit/ServiceMind.Eligibility.exe,artifacts/aot/ServiceMind.Eligibility.exe
```

The runner starts each executable on a separate ephemeral loopback port, checks the home page and compares HTTP decision bodies. A passing run establishes compatibility on that target. [Chapter 33](../book/chapters/33-measuring-application-and-workflow-performance.md) shows how to measure time to the first useful response.

## Read the result

For each executable, the script prints one line:

```text
artifacts/jit/ServiceMind.Eligibility.exe passed 10 HTTP cases and the home page check.
artifacts/aot/ServiceMind.Eligibility.exe passed 10 HTTP cases and the home page check.
```

It stops with an error at the first unexpected status or reason, or when the two builds return different decision bodies. These checks cover the eligibility contract only. Sustained load and the complete workflow need their own measurements.
