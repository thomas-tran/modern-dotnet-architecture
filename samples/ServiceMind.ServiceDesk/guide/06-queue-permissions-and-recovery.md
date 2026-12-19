# Follow a service desk handoff and rehearse recovery

Try queue permissions after Chapter 21 and the local PostgreSQL rehearsal after Chapter 30. Use fictional tickets and a fresh data directory.

```powershell
dotnet run --project src/ServiceMind.ServiceDesk -- --Demo:Data artifacts/queue-lab
```

1. Open the [service desk](http://127.0.0.1:5082/desk.html) as Maya and report a VPN problem.
2. Switch to **Service Desk analyst**. Open the incident, add a private triage note and hand it to **Network Support**. The incident leaves the list. As **Payroll Support analyst**, check that it is absent from your queue as well.
3. As **Network Support analyst**, open the incident. The original response time and private activity are available. Escalate the incident to critical.
4. As **Network on-call responder**, acknowledge the alert in the on-call inbox. This account can acknowledge the alert without access to the incident or its notes. As Maya, you can still see your incident and current queue.

The application checks the current queue every time an actor opens, changes or requests a draft for an incident. A handoff changes the access decision at commit time. On-call grants cover only their alert queues. A payroll specialist can publish payroll status. A knowledge publisher needs a separate support queue role to use the copilot on incident records. [Application queue policy](../src/ServiceMind.ServiceDesk/Desk/DeskAccess.cs)

## Reproduce the local evidence

Use .NET 10, PowerShell 7, Node.js 22.14 or later, and Docker with Linux containers.

```powershell
dotnet build ServiceMind.ServiceDesk.slnx -c Release
& ./scripts/Test-ServiceMindProduction.ps1 -Binary ./src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -VerifyLocalRecovery
```

Omit `.exe` on macOS or Linux. The test uses a web process, signed test users and PostgreSQL. It sends authenticated incident and search reads mixed with payroll lookup writes. Then it stops and restarts its PostgreSQL container at the same endpoint and observes the readiness probe. It restores a logical dump into a different database and starts a second host against it to verify the recovered workflow and queue permissions.

Review `local-load.json` and `local-recovery.json` in the printed proof directory. Compare the measured database restart with the original Azure recovery hypothesis. Explain which records would establish data loss if an operation committed between a backup and a failure. The [Azure pilot runbook](../infra/azure/PILOT.md) describes the separate live Entra, managed failover and point-in-time restore checks.
