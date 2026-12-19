# Run the ServiceMind onboarding demo

ServiceMind follows two fictional team members through onboarding. Maya asks for repository access, a workspace, a database, team tools and training. Priya reviews the terms she sees. Daniel submits his own plan and shows that he finished training while keeping his exam score private. Both journeys run locally with a simulator for external resources.

## Start ServiceMind

With .NET 10, open PowerShell 7 in the repository root and run:

```powershell
dotnet run --project src/ServiceMind.Demo -- --Demo:Data artifacts/demo
```

Open the [onboarding lab on your laptop](http://127.0.0.1:5082/index.html). The data directory holds four SQLite files. `requests.db` belongs to the Requests module: cases, revisions, decisions, receipts, assistant grants, training evidence, the resource outcomes it has accepted or released, and its outbox. `fulfilment.db` belongs to the Fulfilment module: jobs, tasks, attempts, task activity and its outbox. `application.db` keeps the timeline, notifications, demo controls and the local relay's deliveries. `provider.db` represents the provider’s independent state. Restart using the same directory to continue a saved plan. Use a fresh directory or a new plan ID for another run. When the React workspace has been built, the root URL opens it and the lab remains available at this explicit address.

With Docker Desktop configured for Linux containers, use the Compose file from the same repository root:

```powershell
docker compose -f infra/local/compose.demo.yaml -p servicemind-demo up --build
```

Open the same address. Docker binds the port to loopback and retains the data in a named volume. Use fictional data and the built-in synthetic accounts. Stop the stack from a second terminal when finished:

```powershell
docker compose -f infra/local/compose.demo.yaml -p servicemind-demo stop
```

## Follow Maya’s plan

1. **Save and confirm the ticket.** As Maya, choose **Save and suggest terms** and confirm the proposed seven days. The case now has review revision 1.
2. **Make a stale review visible.** Open a second browser tab, choose Priya and open plan P12. Return to Maya’s tab and confirm three days, creating revision 2. In Priya’s tab click **Approve displayed revision**. The stale approval receives a conflict. Refresh the plan, check three days and approve revision 2.
3. **Watch tasks progress.** After approval, the database, tools and course assignment can finish. Repository and workspace tasks wait for verified completion. As Oliver, open P12 and choose **Record course completion** once the course is assigned. Return to Maya and refresh or choose **Watch progress**. The plan completes when all five task outcomes are recorded.
4. **Give the assistant a limited view.** As Maya, choose **Grant assistant read**. Switch to Assistant, enter P12 and open it. Only progress and task states are returned. Open that view in a second tab and start **Watch progress** while Maya revokes the grant in her tab. The stream ends.
5. **Cancel the plan.** As Maya, click **Cancel plan**. Wait for cleanup, then inspect the task list. Her existing Inventory repository access remains. The simulator releases resources created by that plan.

To demonstrate reuse, create a fresh Maya plan, set a duration of one to three days and select **Reuse Maya’s existing three-day database** when confirming terms. The demo links an existing simulator resource and preserves it on cancellation.

## Make delivery fail without losing the approval

Use a fresh Maya plan ID. Before Priya approves, choose Oliver and enable **Pause relay**, **Pause timeline**, and **Lose next provider reply**. Approve as Priya. Oliver’s **Inspect** view shows the saved decision and two staged messages, the approval and the fulfilment instruction, neither yet relayed. There are no tasks yet: Fulfilment creates them when the instruction reaches it.

As Oliver, clear the relay pause and leave Timeline paused. The worker runs eligible tasks. The simulator saves an allocation but loses one reply, so the worker finds the existing result using that operation’s identifier. Compare the operator ledger before and after recovery. The same provider reference belongs to the same operation. Notifications can advance while Timeline is paused. Clear the Timeline pause to see its own deliveries catch up.

To cancel during a missing reply, also enable **Pause recovery after losing the reply** before approval. Wait until the plan shows **Reconciling**, cancel as Maya, and then clear **Pause provider** as Oliver. The worker finds the original resource and releases it. Restart the same host to see the saved outcome. For expiry, use Oliver’s **Expire temporary database** on a plan with an active database created by the simulator. That advances the saved due time. The worker releases the original database and retains the earlier approval.

## Follow Daniel’s evidence

1. Switch to Daniel and save P84. The sample ticket says “until sprint end.” The assistant asks for a duration. Confirm three days and have Priya approve.
2. Open P84 as Daniel. The training assignment can finish while the database, workspace and repository wait for evidence.
3. Choose **Present course completion**. The browser requests a fresh challenge. The built-in training issuer and holder produce a signed SD-JWT presentation, and the verifier checks it before ServiceMind saves a receipt.
4. Refresh or watch progress. The three remaining tasks can now proceed. The issuer’s exam score stays out of the presentation. In the automated scenario, a repeat of the same presentation is refused after the challenge is consumed.

## Try an optional local model

The demo uses a deterministic extractor by default. If you already have Ollama and a local model, check the installed model name with `ollama list`. Set that name when starting a fresh demo data directory:

```powershell
$model = 'qwen3:1.7b'
dotnet run --project src/ServiceMind.Demo -- --Demo:Data artifacts/demo-model --Demo:OllamaModel $model
```

The adapter asks the runner for a structured duration and checks it against the ticket. If the output is invalid, timed out, or unsupported by the ticket, the rules path still supplies the candidate or clarification. Confirmed terms, approval and provisioning use the same application operations in either mode. [Ollama structured output](https://docs.ollama.com/capabilities/structured-outputs)

## Use the React workspace

The same host serves a React workspace for the onboarding journey. Build it once with Node.js 22.12 or later, then restart the demo:

```powershell
Push-Location frontend
npm ci
npm run build
Pop-Location
dotnet run --project src/ServiceMind.Demo -- --Demo:Data artifacts/workspace-demo
```

The [root address](http://127.0.0.1:5082/) now opens the workspace. Choose a persona from the selector, then open **Onboarding** to follow the same plans, approvals and evidence as in the browser lab. The persona selector exists only in the synthetic demo.

## Verify the demonstration

On Windows, run the end-to-end acceptance exercise from the repository root:

```powershell
dotnet build src/ServiceMind.Demo
$binary = 'src/ServiceMind.Demo/bin/Debug/net10.0/ServiceMind.Demo.exe'
$data = "artifacts/demo-check-$([Guid]::NewGuid().ToString('N'))"
& ./scripts/Test-ServiceMindDemo.ps1 -Binary $binary -DataPath $data
```

With a fresh container stack already running, run the same scenario against its loopback endpoint:

```powershell
& ./scripts/Test-ServiceMindDemo.ps1 -Address http://127.0.0.1:5082
```

To check the workspace in a browser, install Playwright's Chromium once with `npx playwright install chromium` in `frontend`, or pass `-Chrome` with the path of an installed Chrome:

```powershell
dotnet build src/ServiceMind.Demo -c Release
& ./scripts/Test-ServiceMindWorkspace.ps1 -Binary src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe -DataPath "artifacts/workspace-test-$([guid]::NewGuid())"
```

[Local production verification](../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) runs the staff and contractor journeys against PostgreSQL, RabbitMQ and signed test identities.

The IT service management labs that once shared this host, from headset requests to the Azure pilot, now live in the separate [service desk sample](../samples/ServiceMind.ServiceDesk/README.md).

The host composes the Requests and Fulfilment modules. In the demo profile each keeps its own SQLite file, and a local relay carries their messages to Fulfilment, Requests, Timeline and Notifications. The integration and production profiles keep each module in its own PostgreSQL schema and use Sinew's outbox, inbox and broker instead. Chapter 25 introduces the PostgreSQL and RabbitMQ integration design. Chapters 27–30 develop the Azure and operational path.
