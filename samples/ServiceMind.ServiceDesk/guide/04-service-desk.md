# Triage a VPN incident and check payroll status

Use this optional companion lab after Chapter 29. It revisits the durable records in Chapters 12–14 and the access decisions in Chapter 21. You need the .NET 10 SDK, PowerShell 7 and a browser. Run from the `samples/ServiceMind.ServiceDesk` folder with fictional data.

```powershell
dotnet run --project src/ServiceMind.ServiceDesk -- --Demo:Data artifacts/desk-lab
```

Open the [Service desk](http://127.0.0.1:5082/desk.html). The local host uses synthetic accounts and runs without an AI model.

## Preserve the response clock through handoff

1. As **Maya**, file a VPN incident affecting one person. Enter a symptom such as “VPN fails after sign-in.” Record the incident ID, opening time and original response deadline.
2. As **Oliver**, open that incident. Choose **Acknowledge and triage** and enter a private note. Save the action. Then choose **Hand off**, select **Network Support** and add the reason for transfer. Check that the queue changed and the opening time, deadline and first acknowledgement stayed the same.
3. Choose **Escalate to critical** and record a reason such as “Support confirmed wider impact.” Open the new **Network On-call** alert and acknowledge it. The alert leaves the pending list. Its acknowledgement stays in the operator’s private activity. Try an organisation-wide VPN report as Maya to see the initial priority rule raise an alert at intake.
4. As Oliver, choose **Propose a resolution** and enter a message intended for Maya. As Maya, reopen the incident. You should see the resolution and no private activity. Select **Confirm recovery** after reading the proposed fix. The case now shows **Recovery confirmed**.

The demonstration uses elapsed UTC time and response targets of 15 minutes for P1, four hours for P2 and 24 hours for P3. Handoff preserves the original target. Escalation raises the on-call alert immediately and keeps the original target available for audit. An on-call alert is durable work in the app’s operator inbox. The lab uses no external pager or business calendar.

## Publish a payroll update

1. As **Maya**, select **Check status**. With fresh data you should see **No confirmed outage**. Choose **Report a payroll issue** and file a report. The report enters the Service Desk queue for human triage. As Oliver you can hand it to **Payroll Support**.
2. As Oliver, save a **Confirmed outage** draft with a public message. Switch to Maya and check status again. The draft stays private and the result still has no confirmed outage.
3. As Oliver, select **Publish this draft**. Switch to Maya and check again. The page shows the confirmed outage and publication version. Try a restoration draft and publish it as version 2 to observe the transition to **Restored**.
4. Open the original payroll report. Checking status and publishing a restoration leave the report untouched. Only a proposed resolution and the requester’s recovery confirmation can record a verified repair.

The [incident store](../src/ServiceMind.ServiceDesk/Desk/IncidentStore.cs) retains the original deadline, the current queue and the private activity. A critical incident and its alert commit together. The [payroll status store](../src/ServiceMind.ServiceDesk/Desk/PayrollStatusStore.cs) retains the publication version observed on each lookup. Reusing a lookup ID returns its original observation. A new ID checks the latest publication.

## Verify the workflows over HTTP

```powershell
dotnet build ServiceMind.ServiceDesk.slnx -c Release
& ./scripts/Test-ServiceMindDesk.ps1 -Binary ./src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -DataPath "artifacts/desk-test-$([guid]::NewGuid())"
```

On macOS or Linux, omit the `.exe` suffix. The script confirms the local model runner is unavailable, then checks critical routing, handoff, stale actions, restricted notes, payroll publication and restart. It expects one alert per critical incident and a separate requester confirmation for recovery. The [PostgreSQL integration check](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) repeats the main actions with signed test identities.
