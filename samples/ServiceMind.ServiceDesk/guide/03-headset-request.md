# Request and deliver a headset

This optional exercise follows Chapter 15. You need the .NET 10 SDK, PowerShell 7 and a browser. Work in the `samples/ServiceMind.ServiceDesk` folder of the repository and use fictional data.

```powershell
dotnet run --project src/ServiceMind.ServiceDesk -- --Demo:Data artifacts/headset-lab
```

Open [Equipment requests](http://127.0.0.1:5082/equipment.html). The page shares the host and local database with the service desk. The catalogue contains a wired USB headset and a wireless headset.

1. As Maya, submit the wired headset request. Open the equipment page in a second tab, switch to Priya and open the same request in her queue. Both tabs show revision 1.
2. As Maya, change the model to wireless and save. Maya’s tab now shows revision 2. As Priya, approve the displayed revision in the older tab. Expect a conflict that tells you to refresh.
3. As Priya, refresh and approve revision 2. Record the decision ID and dispatch task ID. The request is awaiting dispatch.
4. Switch to Oliver and open the request. Record a fictional dispatch reference such as `DEMO-15`. The request now shows Dispatched and the same task ID.
5. Switch back to Maya and confirm receipt. The request now shows Received. Restart the host with the same data directory, reopen the request and check that the original decision, dispatch task and receipt survived.
6. Try a second request and decline it as Priya. Oliver can see the decision. There is no dispatch task.

The [equipment store](../src/ServiceMind.ServiceDesk/Equipment/EquipmentStore.cs) retains each terms revision with its catalogue version and model name. The decision references the approved revision. The operator records when the headset was dispatched, and the requester records receipt. The dispatch task is durable work for a person. It requires no broker delivery, inventory connector or model.

Compare the module boundary with [Chapter 7](../../../book/chapters/07-designing-a-modular-monolith.md), the revision check with [Chapter 9](../../../book/chapters/09-modelling-business-rules-approvals-and-concurrency.md) and the decision transaction with [Chapter 12](../../../book/chapters/12-reliable-messaging-with-the-transactional-outbox.md). Which record answers who approved the exact model? Which event would cause an analyst to count the request as fulfilled?

## Verify the API

```powershell
dotnet build ServiceMind.ServiceDesk.slnx -c Release
& ./scripts/Test-ServiceMindEquipment.ps1 -Binary ./src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -DataPath "artifacts/headset-test-$([guid]::NewGuid())"
```

On macOS or Linux, omit the `.exe` suffix. The script starts and restarts its own loopback host with a fresh data directory. It replays the approval with the same idempotency key, checks that the decision and task IDs survive, and tests stale review, caller isolation, dispatch, receipt and decline. The [PostgreSQL integration check](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) repeats the core path with signed test identities.
