# .NET mechanism lessons

Run from the repository root with the .NET 10 SDK:

```powershell
dotnet build src/ServiceMind.Lessons -c Release
dotnet run -c Release --project src/ServiceMind.Lessons -- verify
```

The project runs in JIT mode and pins Microsoft.Data.Sqlite 10.0.16. It illustrates individual storage and validation properties. It does not implement the complete ServiceMind workflow or extend the Native AOT guarantee of the eligibility host.

| Command | Chapter | Input or observation |
| --- | --- | --- |
| race | 10 | Stale review, rollback and competing approvals on separate connections |
| contracts | 12 | Additive field accepted; changed revision type rejected |
| producer <new-db> | 14 | D4, receipt, M9 and E9 share one transaction |
| consumer <same-db> | 15 | Subscriber-scoped inbox and operation-scoped effects |
| candidate [json-file] | 20 | Exact fields and types; explicit semantic counterexamples |
| retrieval | 21 | Tenant and current document access; hostile permitted content |
| plan | 22 | Versioned task accounting and restricted recorded tool choices |
| disclosure | 25 | Digest relationship; no issuer signature or holder proof |
| challenge | 26 | One-time acceptance after protocol verification |
| backlog [arrival service outageSeconds] | 35 | Illustrative constant-rate arithmetic |
| verify | All above | Normal lessons and expected failures from controlled bad variants |

Producer refuses an existing file. Consumer creates its tables once. Keep the sender's actual file for the receiver and choose another filename to repeat.

The deliberate fault commands are race-without-revision-guard, producer-early-commit <new-db>, consumer-shared-inbox <producer-db> and backlog 40 40 60. Each must exit with an error. The verify command catches those expected errors and inspects the resulting invariants.

LessonSupport.cs contains connection, parameter-binding, check and temporary-directory helpers. Program.cs dispatches the commands and combines their verification. book/lesson-sources.json maps printed C# to source. scripts/Test-Companion.ps1 checks those mappings, runs this project and compiles the book's standalone C# lessons. An optional Binary argument checks the published eligibility host.

SQLite serialises writes differently from PostgreSQL. These fixtures do not establish PostgreSQL concurrency, transport acknowledgement, authentication, live-model quality, issuer trust policy or cloud behaviour.
