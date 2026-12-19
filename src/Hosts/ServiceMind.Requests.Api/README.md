# Run the ServiceMind Requests API

The Requests host follows Maya's database case from saved intake to cancellation. It uses .NET 10, Sinew and a local SQLite file. All accounts are synthetic. Run the host directly on loopback with fictional data.

The host is small. It maps the Requests module's endpoints and supplies the lab's caller adapter. The operations, rules and storage live in the module, [src/Modules/Requests](../../Modules/Requests/ServiceMind.Requests/RequestsModule.cs). A `ConnectionStrings:Requests` setting selects the module's PostgreSQL adapter instead of SQLite.

## Start with a fresh case

From PowerShell 7 at the repository root, start the host and keep that terminal open. Reusing a database path resumes its saved cases.

```powershell
dotnet run --project src/Hosts/ServiceMind.Requests.Api -- --database artifacts/reader-r42.db
```

In another terminal, create and read R42.

```powershell
$base = 'http://127.0.0.1:5081/requests'
$maya = @{ 'X-Lab-Actor' = 'maya' }
$intake = @{ id = 'R42'; ticket = 'Development database for 7 days.' } | ConvertTo-Json
Invoke-RestMethod $base -Method Post -Headers $maya -ContentType 'application/json' -Body $intake
Invoke-RestMethod "$base/R42" -Headers $maya
```

The header selects Maya or Priya in the Inventory tenant, a reviewer in a separate tenant, or an assistant. The values are maya, priya, other-reviewer and assistant. The API checks the declared Sinew caller kind before dispatching a handler. The store scopes its records by tenant and checks the requester's relationship to the case. Priya is the fixture's designated reviewer for Inventory. The separate tenant's reviewer cannot read or approve R42.

| Method and path | Input | What to expect |
| --- | --- | --- |
| POST /requests | id, ticket | 201 for new intake, 200 for the same caller and original ticket, 409 for changed input under that ID |
| GET /requests/R42 | None | The case and its current terms for Maya or Priya |
| PUT /requests/R42/terms | expectedRevision, days | A new revision for changed terms between 1 and 7 days, while the review is open |
| POST /requests/R42/approval | expectedRevision, optional Idempotency-Key header | A saved decision for a current pending revision. A retry with the same key and revision returns the same decision |
| POST /requests/R42/cancellation | expectedRevision | The requester's cancellation and any recorded approval history |

A stale revision returns 409. A read outside the actor's scope returns 404. A disallowed caller kind returns 403. The user who submitted a case cannot approve it even when they have reviewer authority. Reusing an Idempotency-Key for a different approval returns 409.

Every refusal is an `application/problem+json` body with `type`, `title`, `status`, `detail` and a stable `reason`, such as `request-changed` or `caller-kind-not-allowed`. Scripts should match on `reason`. The host checks the caller before it reads a request body, so a missing actor returns 401 even when the body is malformed.

Approval commits the case state, decision, directed allocation work and approval fact. Cancelling an approved case retains the decision and stages a separate instruction for the original operation. Sinew's message stager writes those envelopes in the same transaction: into the SQLite file's `outbox` table here, or into Sinew's PostgreSQL outbox on the durable stack. This host runs no relay, so the SQLite outbox keeps those envelopes for inspection. The [onboarding demo](../../../guide/02-servicemind-demo.md) runs the relay, the broker and Fulfilment.

## Verify the lifecycle

On Windows, build and run the PowerShell acceptance exercise. It starts the host on a free loopback port, creates its own disposable database and restarts the process before its final read.

```powershell
dotnet build src/Hosts/ServiceMind.Requests.Api
$binary = 'src/Hosts/ServiceMind.Requests.Api/bin/Debug/net10.0/ServiceMind.Requests.Api.exe'
$db = "artifacts/requests-$([Guid]::NewGuid().ToString('N')).db"
& ./scripts/Test-Requests.ps1 -Binary $binary -Database $db
```

The test exercises seven-day and three-day terms, rejected stale approval, denied callers and simultaneous competing approvals. It then replays the winning approval with its Idempotency-Key and expects the original decision, and expects 409 for the same key with revision 1 and for a new key. The final read must show cancellation of revision 2 and the original decision and operation IDs. The script prints the retained SQLite path.
