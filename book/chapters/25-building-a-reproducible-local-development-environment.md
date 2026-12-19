# Chapter 25. Building a reproducible local development environment

Oliver reruns the automated expiry rehearsal for Daniel's case after restarting the lab. Alex follows the same steps on another machine and sees a different result. One machine retained its database volume. The other started with new data. On both machines, the PostgreSQL and RabbitMQ containers report as running.

Before diagnosing application code, establish which processes, data and configuration the exercise actually used. A **reproducible environment** records enough of those inputs for another developer to repeat the observation.

A **container image** packages a process and its dependencies. A **container** is an instance of that image. A **volume** retains data independently of a container's lifetime. A **network** supplies communication between named services. Those terms describe different parts of the restart experiment.

## Locate each responsibility

The eligibility web application from Chapters 2 and 8 needs no database or broker. The durable reference design adds PostgreSQL, RabbitMQ and a provider simulator. Keep those two scopes visible. Figure 25.1 shows the durable local target.

```mermaid
flowchart TB
    accTitle: Figure 25.1
    accDescr: The browser connects to the web process. PostgreSQL and RabbitMQ each have retained volumes. The relay moves work from PostgreSQL to RabbitMQ. A consumer uses those dependencies and an independently controlled provider simulator. Optional Analysis uses a local inference runner.
    Browser[Host browser] --> Web[ServiceMind web process]
    Web --> PG[(PostgreSQL with retained volume)]
    Relay[Relay component] --> PG
    Relay --> MQ[RabbitMQ with retained volume]
    MQ --> Consumer[Consumer and provider worker]
    Consumer --> PG
    Consumer --> Simulator[Independently controlled provider simulator]
    Analysis[Optional Analysis worker] --> Model[Local inference runner]
    class PG store
    class Relay,MQ messaging
    class Simulator,Model external
```

*Figure 25.1. The local target separates responsibilities and retained state. Several application components may share one host while keeping their owners and failure points distinct.*

PostgreSQL holds owned application tables and messaging state. RabbitMQ retains configured deliveries. A relay discovers outgoing rows. A consumer commits a local effect. A later worker calls the simulator. Stopping one stage should leave the records needed by its successor.

A simulator should retain its resources independently when testing an application restore. Otherwise resetting both systems can conceal the very divergence Chapter 30 investigates. It also needs controls for delayed success, lost replies and lookup by original operation identity.

## Start the two infrastructure dependencies

**Docker Compose** reads one configuration to run a set of related containers. Its file uses **YAML**, a text format where indentation expresses nesting. Keep the printed indentation when saving the file. The container images in this exercise require an engine configured to run Linux containers. [Compose application model](https://docs.docker.com/compose/intro/compose-application-model/)

With Docker running, check that `docker version` reports both client and server information and `docker compose version` reports the Compose tool. Save the following as `compose.yaml` in a dedicated exercise directory. It pins the same PostgreSQL 17.6 and RabbitMQ 4.1.8 versions as `infra/local/compose.integration.yaml`, the file that the production verification script, `scripts/Test-ServiceMindProduction.ps1`, starts. That file uses the Alpine variant of the PostgreSQL image and differs in credentials and health checks. It publishes no RabbitMQ management port and lets Docker choose the host ports. Treat this one as a smaller exercise copy.

```yaml
services:
  postgres:
    image: postgres:17.6
    environment:
      POSTGRES_DB: servicemind
      POSTGRES_USER: lab
      POSTGRES_PASSWORD: sample-local-only
    ports:
      - "127.0.0.1:5432:5432"
    volumes:
      - pgdata:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U lab -d servicemind"]
      interval: 5s
      timeout: 3s
      retries: 20
  rabbitmq:
    image: rabbitmq:4.1.8-management
    hostname: rabbitmq
    environment:
      RABBITMQ_DEFAULT_USER: lab
      RABBITMQ_DEFAULT_PASS: sample-local-only
    ports:
      - "127.0.0.1:5672:5672"
      - "127.0.0.1:15672:15672"
    volumes:
      - mqdata:/var/lib/rabbitmq
    healthcheck:
      test: ["CMD", "rabbitmq-diagnostics", "-q", "check_running"]
      interval: 5s
      timeout: 5s
      retries: 20
volumes:
  pgdata:
  mqdata:
```

The credentials are synthetic local values. Published ports bind to loopback. The fixed RabbitMQ hostname keeps the default node name stable across recreation with a retained volume.

Run from that directory.

```powershell
docker compose -p servicemind-book config
docker compose -p servicemind-book up -d
docker compose -p servicemind-book ps
```

The first command checks the composed configuration. The next starts this named project. The last shows process and health state. A conflicting host port can prevent the intended mapping even when the image itself is usable.

The PostgreSQL health check asks whether the server accepts connections. RabbitMQ's check asks whether the broker application is running. A node-level ping can succeed before that application finishes booting. Dependency health is one prerequisite, followed by application configuration, schemas and actual work.

### Inspect readiness without confusing it with correctness

Run the dependency probes.

```powershell
docker compose -p servicemind-book exec -T postgres psql -U lab -d servicemind -c "SELECT 1;"
docker compose -p servicemind-book exec -T rabbitmq rabbitmq-diagnostics -q check_running
```

The SQL query establishes that the selected database can execute the statement under that container-side connection. The broker probe establishes that the RabbitMQ application inside the container is running. They do not verify the host application's exact credential path, module grants, schemas or message destinations.

A running durable application needs further checks. It must connect from its actual host, find the expected schema, use the correct roles and send or receive under the configured topology. Keep those checks separate so a failure can be assigned to the right layer.

## Configure addresses from the caller's location

A loopback address means the machine or network namespace of the calling process. A host application can use the published localhost ports. An application container normally uses the service names `postgres` and `rabbitmq` on its Compose network.

Read the address as if you were the process opening the connection.

| Caller | PostgreSQL address in this Compose example | Why it works |
| --- | --- | --- |
| Lab running on the host | `127.0.0.1:5432` | The published host port forwards to the database container. |
| Application on the same Compose network | `postgres:5432` | The service name resolves to the database on that network. |

Moving the application into a container changes the meaning of its loopback address even when the database is healthy. First identify the caller and correct its address. Restarting the database cannot change where the client looks. A model runner left on the host needs an address that the container can reach. Docker Desktop provides `host.docker.internal` for the host. On Linux, add `extra_hosts: ["host.docker.internal:host-gateway"]` to the service first.

A **configuration source** supplies settings to the host, such as environment variables or a development settings file. Record the selected database, broker, provider endpoint, model endpoint and enabled background roles. Keep secrets out of ordinary startup output. Safe diagnostics can show the environment name and configured destination names.

| Observation | Likely boundary to inspect |
| --- | --- |
| Host port cannot be bound | Another process or project owns the published port. |
| Name resolution fails in a container | The configured service name or network is wrong. |
| Network connection opens but login fails | Credentials, role or target database differ. |
| Login works but tables are absent | Migrations or selected schema are missing. |
| Queue exists but messages never arrive | Publisher routing, bindings or permissions need inspection. |

The table supplies starting hypotheses. Inspect the actual error before widening access or changing unrelated code.

## Add the application in dependency order

The Compose file runs the two dependencies only. Starting the containers is not the integration. Add the application in this order.

1. **Record the source revision.** Keep SDK, image versions, project name and safe configuration with the experiment.
2. **Apply owned schemas.** Install Requests and Fulfilment tables and the selected Sinew message-store schema using the deployment identity.
3. **Create the message topology.** Establish the fulfilment destination and independent approval subscribers before publishing their facts.
4. **Start the implemented roles.** Confirm that web, relay and consumers point to this same intended environment.
5. **Submit and approve a synthetic case.** Inspect the decision, receipt and outgoing obligations from the actual entry path.
6. **Follow one effect.** Confirm the consumer job, original operation and simulator reference before claiming readiness.
7. **Interrupt a dependency.** Stop the broker, accept an approval and verify that its outgoing row is retained.
8. **Restore and reconcile.** Bring the broker back, resume the original operation, then count intended effects and remaining uncertainty.

Use Chapters 12 and 13 to observe the smaller storage relationship first. The continuous application must acquire evidence on its real PostgreSQL, transport and simulator path. Figure 25.2 shows the order in which those observations are collected.

```mermaid
sequenceDiagram
    accTitle: Figure 25.2
    accDescr: Start the named project and check dependencies. Apply and verify the schema before starting the selected roles. Check their actual connections and messaging entities, then interrupt delivery in an approved case and inspect the retained work and reconciled outcome.
    participant D as Developer
    participant I as Infrastructure
    participant M as Migration step
    participant H as Application hosts
    participant A as Acceptance exercise
    D->>I: Start named project
    I-->>D: Dependency probes pass
    D->>M: Apply expected schema revision
    M-->>D: Schema result
    D->>H: Start roles with selected configuration
    H-->>D: Actual connection and topology results
    D->>A: Run one approved case and interrupt delivery
    A-->>D: Retained records and reconciled outcome
```

*Figure 25.2. Process health, schema compatibility and business recovery are separate observations collected in a deliberate order.*

The production verification script automates most of these steps on a fresh Compose project. It runs the `migrate` role and starts the web role. It stops RabbitMQ before a reviewer approves a synthetic case, checks that the approval's outgoing row waits in the outbox, then starts the worker once the broker is back. The worker creates its missing queues and exchanges as it starts, which covers step 3. The provider fixture records the first database allocation but drops its reply, and the script checks that the worker reconciled the original operation into exactly one allocation. The script does not record the source revision, and it uses one database login for migration and every role. Along the way it also checks the authorisation, evidence, expiry and cancellation rules from earlier chapters.

The script needs PowerShell 7, the .NET 10 SDK, Docker with Compose, and Node.js 22.14 or later, which runs its provider fixture. Build the solution, then run the script from the repository root.

```powershell
dotnet build ServiceMind.slnx --configuration Release
./scripts/Test-ServiceMindProduction.ps1 -Binary ./src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe
```

On macOS or Linux, leave out `.exe`. A failed check stops the script with a message that names it. Each run uses a new Compose project name, removes its containers and volumes when it finishes, and keeps the provider fixture's records under `artifacts/production-proof/` for inspection.

**Alternatives.** Aspire, called .NET Aspire in earlier releases, declares the same environment in code. Its AppHost project adds PostgreSQL and RabbitMQ containers with `AddPostgres` and `AddRabbitMQ`, passes connection details to each project with `WithReference` and orders startup with `WaitFor`. A ServiceDefaults project gives each host OpenTelemetry, health checks, service discovery and HTTP resilience. Testcontainers for .NET, which Chapter 26 uses for the PostgreSQL adapter tests, starts throwaway containers from test code. Choose Aspire when a team runs several .NET hosts together every day, and Testcontainers when a test must own its dependencies. Compose plus scripts fits this chapter's drill better, because project names and volumes stay visible to plain `docker compose` commands and a script can stop the broker during an approval. [Aspire AppHost](https://aspire.dev/get-started/app-host/) · [Testcontainers for .NET](https://dotnet.testcontainers.org/)

## Choose restart or reset deliberately

A **restart** should preserve the project's named volumes. A **reset** deliberately discards selected state. They answer different questions.

Restart the dependencies with `docker compose -p servicemind-book restart`. After they recover, inspect the same database records. In the durable application drill, a retained outbox row should remain discoverable.

Stopping the project with `down` retains named volumes by default. Adding `--volumes` removes that project's volumes and its exercise data. Before a deliberate fresh run, confirm the directory and project name identify only the disposable lab.

Do not reset data merely because a migration or replay test failed. Preserve the evidence needed to understand the failure. A reproducible bug includes the configuration and surviving state that caused it.

### Exercise the two machines

Give Alex and Oliver the same case identity and ask what they must compare before examining code. They need the application revision, environment selection, schema version, project volumes and actual provider state.

Then restart only the database and broker while keeping the application configured. Connection retries may occur. Correct recovery requires the original business identities to remain intact, not an operator recreating the request.

## Run, expect, break

**Run.** From the repository root, ask Compose to resolve the integration file that the production verification script uses, under a named project. The command starts nothing.

```powershell
docker compose -f infra/local/compose.integration.yaml -p servicemind-book config
```

Your earlier exercise under the same project name is untouched: `config` creates nothing, and that exercise's volumes are `servicemind-book_pgdata` and `servicemind-book_mqdata`.

**Expect.** The resolved model names every project resource. The volumes appear as `name: servicemind-book_postgres-data` and `name: servicemind-book_rabbitmq-data`. Each port entry shows `host_ip: 127.0.0.1` and no `published` value, so Docker chooses a free host port at start-up and the script asks for it with `docker compose port`.

**Break.** Run the same command without `-p servicemind-book`. Compose reports no error, but the volumes become `name: local_postgres-data` and `name: local_rabbitmq-data`, named after the file's directory. The same file under another project name starts against different, possibly empty, volumes. That is how Oliver and Alex can see different results from one recipe, and why the production script chooses a fresh project name for every run.

The environment now has explicit addresses, retained dependencies and a procedure for proving the application path. Chapter 26, *Testing the architecture*, asks which test gives evidence for each promise the application makes, and which of those tests need this environment.

[Book contents](../CONTENTS.md) · [Previous chapter](24-integrating-verifiable-evidence-into-business-workflows.md) · [Next chapter](26-testing-the-architecture.md)
