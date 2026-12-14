# Run the ServiceMind Requests API

The Requests host follows Maya's database case from saved intake to cancellation. It uses .NET 10, Sinew and a local SQLite file. All accounts are synthetic. Run the host directly on loopback with fictional data.

## Start with a fresh case

From PowerShell 7 at the repository root, start the host and keep that terminal open. Reusing a database path resumes its saved cases.

```powershell
dotnet run --project src/ServiceMind.Requests -- --database artifacts/reader-r42.db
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
| GET /requests/R42 | — | The case and its current terms for Maya or Priya |
| PUT /requests/R42/terms | expectedRevision, days | A new revision for changed terms between 1 and 7 days, while the review is open |
| POST /requests/R42/approval | expectedRevision | A saved decision for a current pending revision |
| POST /requests/R42/cancellation | expectedRevision | The requester's cancellation and any recorded approval history |

A stale revision returns 409. A read outside the actor's scope returns 404. A disallowed caller kind returns 403. The user who submitted a case cannot approve it even when they have reviewer authority.

Approval commits the case state, decision, directed allocation work and approval fact. Cancelling an approved case retains the decision and stages a separate instruction for the original operation. The SQLite outbox contains the work available for the next relay milestone. The companion's broker and provider walkthroughs describe the next integration.

## Verify the lifecycle

On Windows, build and run the PowerShell acceptance exercise. It starts the host on a free loopback port, creates its own disposable database and restarts the process before its final read.

```powershell
dotnet build src/ServiceMind.Requests
$binary = 'src/ServiceMind.Requests/bin/Debug/net10.0/ServiceMind.Requests.exe'
$db = "artifacts/requests-$([Guid]::NewGuid().ToString('N')).db"
& ./scripts/Test-Requests.ps1 -Binary $binary -Database $db
```

The test exercises seven-day and three-day terms, rejected stale approval, denied callers and simultaneous competing approvals. The final read must show cancellation of revision 2 and the original decision and operation IDs. The script prints the retained SQLite path.
