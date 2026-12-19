# Use the ServiceMind employee and analyst workspace

The React and TypeScript frontend uses the existing minimal APIs. It is served from the same origin as ASP.NET Core, with no separate runtime frontend server or database. In production the existing Entra session and anti-forgery mechanism remain in use. The persona selector is available only in the synthetic demo.

## Run locally

Use .NET 10, Node.js 22.12 or later and PowerShell 7. From the `samples/ServiceMind.ServiceDesk` folder:

```powershell
Push-Location frontend
npm ci
npm run build
Pop-Location
dotnet run --project src/ServiceMind.ServiceDesk -- --Demo:Data artifacts/workspace-demo
```

Open [the workspace](http://127.0.0.1:5082/). The browser displays the employee portal for Maya. The build produces static assets under `wwwroot/workspace`. Docker builds those assets automatically in a separate build stage. The older desk, equipment and knowledge pages remain available for the corresponding book exercises.

## Follow the employee and analyst journey

1. As Maya, report a VPN issue. Open the request and observe its assigned queue and response deadline. Search published knowledge or file an equipment request from the employee overview.
2. Switch to the Service Desk analyst and open the incident queue. Triage and hand off the incident to Network Support. The case leaves the source queue. Switch to the Network Support analyst and open the case. Its original deadline and private timeline are retained.
3. Escalate to critical and switch to the Network on-call responder to acknowledge the alert. The responder sees the alert but has no incident-queue permission. Return to Network Support to propose a requester-visible resolution. Maya confirms recovery from her own case.
4. Follow the [equipment lab](03-headset-request.md) to compare a stale review, dispatch and receipt. Use the [knowledge lab](05-knowledge-copilot.md) to publish, cite and withdraw an article. Payroll Support owns public payroll publication. Operators must review each generated draft before acting.
5. Onboarding now runs as a separate application. Follow the [onboarding lab](../../../guide/02-servicemind-demo.md) for plan revision, human approval, training, cancellation and recovery.
6. Follow the [problem, change and CMDB lab](08-problem-change-cmdb.md) as a specialist analyst and independent change reviewer. Correlate incident revisions, maintain service dependencies and assess, approve and record a manual change.
7. Follow the [major incident and recovery lab](09-major-incident-recovery.md) as incident commander, recovery reviewer, on-call responder and employee. Inspect public service updates and the automatically retained recovery workflow.
8. Follow the [analytics and SLA lab](10-analytics-sla.md) using an enterprise analytics viewer, a specialist analyst, an SLA manager and an employee. Generate the synthetic analytics fixture to explore conditional recovery estimates with a populated training and holdout cohort.

## Verify the React workflow

Run the frontend build first. From the `samples/ServiceMind.ServiceDesk` folder:

```powershell
dotnet build ServiceMind.ServiceDesk.slnx -c Release
Push-Location frontend
npx playwright install chromium
Pop-Location
& ./scripts/Test-ServiceMindWorkspace.ps1 -Binary ./src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -DataPath "artifacts/workspace-test-$([guid]::NewGuid())"
```

Add `-Chrome` with an installed Chrome executable path to use that browser. Omit `.exe` on macOS or Linux. The script runs Playwright against a disposable local host and captures representative desktop and mobile screenshots. The independent [PostgreSQL integration suite](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) verifies API policy under signed test callers. Live Entra browser sign-in remains an Azure pilot gate.

## Local verification results

On 17 December 2026, the React production build and .NET Release build completed successfully. All six Playwright scenarios passed on the native host and the packaged Linux container using the demo profile.

| Browser scenario | Result |
| --- | --- |
| VPN triage, queue handoff, escalation, on-call acknowledgement and requester recovery | Passed |
| Equipment revision, stale review rejection, approval, dispatch, receipt and decline | Passed |
| Payroll status publication and separate incident reporting | Passed |
| Knowledge audience restrictions, cited copilot and article withdrawal | Passed |
| Onboarding approval, delegated access, training, contractor evidence and cancellation | Passed |
| Mobile navigation and viewport layout | Passed |

The signed PostgreSQL and RabbitMQ integration suite also passed, including 225 of 225 mixed requests (16 ms p95 on the local test host), process restart readiness and backup restoration. These measurements describe the local environment. Azure deployment, live Entra sign-in and cloud failover measurements remain pending.
