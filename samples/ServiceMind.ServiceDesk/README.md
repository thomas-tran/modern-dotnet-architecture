# ServiceMind service desk sample

This optional sample is the IT service management suite that grew alongside the book: incidents, payroll status, equipment requests, knowledge and the analyst copilot, problem, change and configuration management, major incidents, analytics and SLAs, calendars and integrations, inventory and paging, governed automation and the Azure pilot. The book's main companion, the onboarding demo in `src/ServiceMind.Demo`, no longer contains any of this code.

The sample is a separate solution. It has its own `global.json`, central package versions, React workspace, scripts and Azure templates, and it references no project outside this folder. The hosting helpers it shares with the onboarding demo (`Hosting/`, `Data/Sql.cs`, `Production/ProductionProfile.cs`, `Production/PostgreSqlReadiness.cs`) are copies, so either application can change without breaking the other.

## Build and run

Use the .NET 10 SDK, Node.js 22.12 or later and PowerShell 7. Run every command from this folder:

```powershell
Push-Location frontend
npm ci
npm run build
Pop-Location
dotnet build ServiceMind.ServiceDesk.slnx -c Release
dotnet run --project src/ServiceMind.ServiceDesk -- --Demo:Data artifacts/desk-demo
```

Open [the workspace](http://127.0.0.1:5082/). The sample uses the same loopback port as the onboarding demo, so run one at a time or pass `--urls` with another port. To build a container image, run `docker build -f src/ServiceMind.ServiceDesk/Dockerfile .` from this folder.

## Labs

1. [Request and deliver a headset](guide/03-headset-request.md)
2. [Triage a VPN incident and check payroll status](guide/04-service-desk.md)
3. [Search, cite and withdraw a knowledge article](guide/05-knowledge-copilot.md)
4. [Follow queue permissions and rehearse PostgreSQL recovery](guide/06-queue-permissions-and-recovery.md)
5. [Use the employee and analyst workspace](guide/07-workspace.md)
6. [Investigate problems, maintain the CMDB and govern changes](guide/08-problem-change-cmdb.md)
7. [Coordinate a major incident and verify a recovery workflow](guide/09-major-incident-recovery.md)
8. [Explore analytics, SLA policy and recovery risk](guide/10-analytics-sla.md)
9. [Publish business calendars and verify managed remediation](guide/11-business-calendar-integrations-remediation.md)
10. [Coordinate inventory, discovery and paging](guide/12-inventory-discovery-paging.md)
11. [Evaluate automation recipes and integration qualification](guide/13-governed-ai-automation-and-qualification.md)
12. [Qualify the Azure pilot](guide/14-live-pilot-qualification.md) with the [pilot runbook](infra/azure/PILOT.md)

## Verify

```powershell
$binary = 'src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe'
& ./scripts/Test-ServiceMindEquipment.ps1 -Binary $binary -DataPath "artifacts/equipment-$([guid]::NewGuid())"
& ./scripts/Test-ServiceMindDesk.ps1 -Binary $binary -DataPath "artifacts/desk-$([guid]::NewGuid())"
& ./scripts/Test-ServiceMindKnowledge.ps1 -Binary $binary -DataPath "artifacts/knowledge-$([guid]::NewGuid())" -VerifyRankerFixture
& ./scripts/Test-ServiceMindWorkspace.ps1 -Binary $binary -DataPath "artifacts/workspace-$([guid]::NewGuid())"
& ./scripts/Test-ServiceMindProduction.ps1 -Binary $binary -VerifyLocalRecovery
```

The workspace check needs `npx playwright install chromium` in `frontend`, or `-Chrome` with the path of an installed Chrome. The production check needs Docker for its disposable PostgreSQL container. The pilot, live provider and restore scripts need a deployed Azure pilot and are not part of local verification.
