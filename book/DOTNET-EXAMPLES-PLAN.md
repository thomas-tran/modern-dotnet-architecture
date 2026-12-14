# .NET reader-example migration

The reader needs C# and .NET for application behaviour and PowerShell 7 for setup, HTTP verification and operations. Python may remain an authoring dependency for manuscript and edition tooling. It is not a reader runtime requirement.

## Ordered implementation

1. Create a JIT .NET 10 console companion for the mechanism lessons. Pin Microsoft.Data.Sqlite and share the connection/transaction helper rather than repeating plumbing.
2. Port concurrency, compatibility, producer, receiver, candidate validation, scoped retrieval, plan accounting, disclosure digest, challenge acceptance and backlog calculation to readable C# files. Preserve their positive, negative, rollback and saved-file cases.
3. Keep the existing plain C# approval, delegated-read and actual SD-JWT protocol lessons. Supply PowerShell commands that compile and execute them from the manuscript.
4. Supply PowerShell companion verification and startup measurement. Keep the old raw startup record's provenance; do not attribute its timings to the new harness.
5. Replace every Python code block and reader-facing Python command. Explain the C# implementation and actual .NET SQLite boundary. Retain SQL, Bicep and YAML for their native purposes.
6. Check printed source against companion files, run the .NET lessons through their public CLI, inspect retained records, exercise deliberate broken variants and verify JIT/AOT HTTP parity.
7. Rebuild and proof the reader editions and refresh the source package. Keep full durable ServiceMind integration and live model/cloud qualification separate from these mechanism lessons.

## Acceptance

No Python code block or Python command is needed to follow the reader edition. Each executable listing has its source home, working directory, prerequisites, command, expected result and interpreted failure. The producer writes the actual file consumed by the receiver. Saved candidate JSON reaches the .NET validator. The console lessons remain explicitly narrower than the full PostgreSQL/RabbitMQ/provider application.

## Completed local evidence

Ten printed C# classes match the runnable console source. Release build, mechanism checks, deliberate bad variants, standalone C# lessons and PowerShell HTTP parity passed. Fresh PowerShell startup samples are recorded separately from the historical measurement. The full application integration and independent publication review remain separate milestones.
