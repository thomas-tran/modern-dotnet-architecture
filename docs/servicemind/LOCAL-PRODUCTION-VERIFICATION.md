# Verify ServiceMind locally before Azure

Run this check from the repository root. You need the .NET 10 SDK, PowerShell 7, Docker with Compose and Node.js 22.14 or later. Docker starts PostgreSQL 17 and RabbitMQ 4. The .NET web and worker processes run on your machine and bind to loopback. The existing browser demo uses its own data and port.

```
dotnet build ServiceMind.slnx --configuration Release
./scripts/Test-ServiceMindProduction.ps1 -Binary ./src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe
```

The recorded run used Windows. On macOS or Linux, pass the same executable path without `.exe`. The launcher allocates ports and creates disposable test identities for each run. It removes the run’s containers, volumes and private test signing key when it finishes. The synthetic provider ledger remains under `artifacts/production-proof/` for inspection.

## What the run exercises

| Journey | Observable result |
| --- | --- |
| Staff approval | An employee confirms revised terms. A stale approval, an unassigned reviewer, an assistant and a token from another tenant are rejected. An approved decision committed during a RabbitMQ outage stays available under the same idempotency key. After recovery, Timeline and Notifications each process their own delivery. The fixture republishes the original approval notification and verifies that one notification is recorded. |
| Staff completion and cancellation | Enrolment through the Moodle REST connector leaves GitHub and desktop access waiting. The worker observes course completion and all five tasks become ready. The provider commits one database allocation and drops the response. ServiceMind reconciles the original allocation. Cancellation releases that database, preserves pre-existing repository access and retains training history. |
| Contractor completion | The contractor presents a holder-bound SD-JWT signed by the independent test issuer. Wrong-account and expired credentials are rejected. The valid presentation discloses course completion without the score and unlocks the remaining tasks even while Moodle shows the course as incomplete. Reuse of the same challenge is rejected. |
| Contractor restart and expiry | Verified progress survives a web restart. The fixture advances only the original database's due time in PostgreSQL, then restarts the worker. ServiceMind releases that database, keeps the other approved tasks in place and settles the later cancellation. The test allows time for the broker relay lease to expire before checking the Timeline entry. |

The run uses real PostgreSQL persistence, RabbitMQ transport, Sinew delivery and SdJwt.Net verification. The provider fixture serves Moodle-shaped responses and records the other provisioned effects. An Azure pilot still has to qualify browser sign-in with Entra, Service Bus delivery, access through GitHub and Azure Virtual Desktop, database grants on the dedicated Azure server and course completion on the selected Moodle site. See the [production implementation plan](PRODUCTION-PLAN.md).
