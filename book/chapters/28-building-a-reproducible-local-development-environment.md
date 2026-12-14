# Chapter 28. Building a reproducible local development environment

Imagine ServiceMind has added request storage. In a restart test, Oliver reports that a saved approval disappeared. Alex follows the same steps on another computer and sees the case return. Before changing the code, they need to check whether the two runs used the same configuration and kept their data in the same place.

A **reproducible environment** records the application revision, tools, dependencies and configuration needed to repeat an experiment. A **container image** packages a process and its dependencies. A **container** is a running instance. A **volume** retains data beyond one container's lifetime. A **network** connects named services.

ServiceMind begins with the single-process eligibility lab. The durable target adds PostgreSQL, RabbitMQ and a provider simulator. This chapter explains that topology and provides a standalone infrastructure recipe. The Compose recipe runs the database and broker. The subsequent design walkthrough starts from those dependencies and traces the checks a working application must pass.

## Identify what each process does

PostgreSQL stores cases, decisions and messaging state. RabbitMQ accepts configured deliveries. The web host accepts requests and commits local decisions. A relay polls committed outgoing work. Consumers commit local effects, and provider workers reconcile external operations.

The same executable can initially host web and background components. Naming them separately in the design helps the developer understand which process must stay active during each failure exercise.

A local model runner is optional for inference evaluation. Keep deterministic input available so an infrastructure problem is distinguishable from a model download or resource shortage.

```mermaid
flowchart TB
    Browser[Browser on host] --> Web[ServiceMind web process]
    Web --> PG[(PostgreSQL)]
    Relay[Relay component] --> PG
    Relay --> MQ[RabbitMQ]
    MQ --> Worker[Consumer and provider worker]
    Worker --> PG
    Worker --> Sim[Provider simulator]
    Analysis[Optional analysis worker] --> Model[Local inference runner]
```

*Figure 28.1. The target local topology distinguishes responsibilities even when several components share one application process.*

## Start infrastructure deliberately

Install Docker with Compose support for the host platform. Save the following illustrative compose.yaml in a dedicated directory for synthetic book data. The recipe uses PostgreSQL 17.6 and RabbitMQ 4.1.8. Both returned to a healthy state after an isolated Compose restart.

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

These are development-only synthetic credentials. Published ports bind to loopback so the sample is intended for local access. Review host port conflicts before starting. A containerized app would connect using service names such as postgres and rabbitmq; a host process uses its mapped loopback ports.

From that dedicated directory, validate and start only this project.

```shell
docker compose -p servicemind-book config
docker compose -p servicemind-book up -d
docker compose -p servicemind-book ps
```

A running container is not proof that migrations, credentials or application permissions work. Health checks establish limited dependency readiness. The RabbitMQ probe checks that the broker application is running. A node-level ping can succeed before broker boot finishes. The fixed container hostname gives RabbitMQ a stable default node name when a developer recreates its container with the retained volume. Compose startup ordering can use health conditions, while application retry and recovery still need to handle a dependency disappearing later. [Compose startup order](https://docs.docker.com/compose/how-tos/startup-order/)

## Distinguish readiness from schema compatibility

The database can accept connections before the application schema exists. A migration step must install the owned tables and the selected Sinew store schema before the durable application runs. Record schema version and failure behaviour.

Likewise, a healthy RabbitMQ instance may have no destinations, bindings or retry queues. The chosen topology mode must create or verify them. A mismatch should produce an actionable startup or configuration failure, rather than a silently unused queue.

The current eligibility project does not use these dependencies. Running it alongside them verifies only the existing advisory feature. Resist interpreting that as an end-to-end durable workflow result.

## Follow startup and acceptance in order

Once Compose reports the services healthy, a workflow test must still check the application's schema, permissions and behaviour. The sequence shows where those checks belong.

```mermaid
sequenceDiagram
    participant D as Developer
    participant C as Compose
    participant I as Infrastructure services
    participant A as ServiceMind workflow
    D->>C: Validate dedicated project configuration
    D->>C: Start PostgreSQL and RabbitMQ
    C->>I: Create containers and volumes
    I-->>D: Report limited health observations
    D->>A: Apply migrations and start configured hosts
    D->>A: Submit and approve synthetic case
    A-->>D: Return observable application state
```

*Figure 28.2. Infrastructure startup, schema readiness and successful application behaviour are separate observations.*

## From healthy containers to a working workflow

1. **Record the checkout.** Save source revision, SDK, container tool and selected image versions.
2. **Validate infrastructure configuration.** Inspect ports, project name, credentials and persistent volumes.
3. **Start and observe dependencies.** Check health, then explicitly test the credentials intended for the application.
4. **Apply migrations.** Use a defined operation with clear ownership and a recorded schema version.
5. **Start the implemented hosts.** Verify their actual configuration points to the intended local services.
6. **Run the acceptance journey.** Submit, review and approve a case, then inspect decision, outbox, job and provider result.
7. **Interrupt a dependency.** Stop broker delivery, approve another case and verify recoverable pending work.
8. **Restore and reconcile.** Count logical operations and confirm there are no stranded cases or unintended allocations.

Use steps 1–3 with the Compose recipe. Steps 4–8 specify an acceptance test for a workflow implementation that uses those dependencies. To exercise the transaction rule by itself, use the SQLite listing in Chapter 14.

## Preserve and remove data consciously

Stopping the project retains named volumes. That allows a restart exercise to verify that pending work survives process replacement. Record which synthetic case IDs belong to the test so the result can be inspected afterward.

```shell
docker compose -p servicemind-book down
```

For a deliberate reset of this dedicated synthetic project, the additional --volumes option removes its retained data. Confirm the project and directory before using it. A reset destroys the evidence needed for a restart test, so export the intended results first.

The image initialization credentials also interact with retained volumes. Changing an environment variable does not necessarily rewrite a database user already initialized in existing storage. Diagnose the actual stored credentials instead of repeatedly editing the compose file.

## Diagnose the three common setup boundaries

First separate a missing tool from an unavailable service. If docker or dotnet cannot be invoked, resolve host installation and command discovery. If the tool runs but the service is unhealthy, inspect that service's logs and configuration. If the service is healthy but the application cannot connect, inspect the application's endpoint and identity.

A container's localhost refers to that container. A host process's localhost refers to the developer machine. Mixing those addresses is a common reason a configuration works from one shell and fails inside a container.

Finally, distinguish a connection from a valid application operation. Database authentication can succeed while schema is missing. Broker connectivity can succeed while a destination is unbound. The setup record should therefore include both connectivity and the actual case journey when the durable application becomes available.

## Keep environment state discoverable

Record the Compose project name, file path and image digests with the experiment. A second copy started from another directory can create a different project and different volumes, making an apparent “lost case” simply a different environment.

Use a dedicated synthetic data boundary. Export the intended case and operation identities before reset. This makes cleanup predictable and prevents a later reader from mistaking leftover data for a fresh successful run.

The same discipline applies to optional model files and generated outputs. They can be large and platform-specific. Keep their acquisition and cleanup separate from the source checkout so a contributor understands what the exercise changes locally.

## Explain addresses from the caller's location

**Loopback** identifies the current machine or network namespace. A host process using localhost reaches the host's loopback interface. A process inside a container using localhost reaches that container. Those are different places.

A **published port** maps a host port to a container port. The Compose recipe publishes PostgreSQL on the host's loopback port 5432. A .NET process running on the host uses that address. An application container on the Compose network normally reaches the postgres service name and container port instead.

The same distinction applies to Ollama. A host-only model runner is not automatically available as localhost from an application container. Choose and document the supported host-to-container route for the platform, or run the model adapter on the host. Diagnose the address before changing credentials or disabling access controls.

A network diagram should therefore identify where the caller runs. The topology in Figure 28.1 is logical. When implementing it, add host and container boundaries so every configured address has a clear interpretation.

## Trace startup across four readiness questions

The process can exist while the application remains unusable. Separate these observations.

| Question | Evidence | What it still leaves open |
| --- | --- | --- |
| Did the container start? | Container state | Whether the service accepts connections |
| Does the dependency answer? | Its health probe | Whether application credentials and schema work |
| Can the application use it? | Connection and schema checks | Whether the intended business transaction works |
| Does the journey recover? | Fault exercise and reconciled operations | Other untested failures and workloads |

A readiness probe reports a chosen condition for accepting work. A liveness probe reports whether a process should be treated as running according to the platform's policy. Restarting a process because a remote dependency is temporarily unavailable can create unnecessary churn. Define probe behaviour for the host's responsibility.

## Walk a failed local connection in order

1. **Locate the client process.** Establish whether it runs on the host or inside a container.
2. **Check the selected address and port.** Compare them with the Compose service and published mapping.
3. **Check dependency state.** Use the named project's service status and bounded logs.
4. **Check credentials.** Confirm the synthetic configured account matches the retained dependency state.
5. **Check schema.** A successful connection with missing application tables needs migration diagnosis.
6. **Run the narrowest application operation.** Distinguish a connection success from a committed case or consumer effect.
7. **Preserve the result.** Record configuration without secrets and the first boundary that failed.

A volume can retain the database created under an earlier password or schema. Changing an environment variable does not necessarily recreate existing data. Investigate the retained state rather than assuming each up command creates a new database.

## Make reset semantics visible to the reader

Stopping a process, removing a container and removing a volume are different actions. A normal restart should preserve accepted work. A deliberate reset of synthetic data creates a new experiment boundary. Name that boundary in the run record.

Do not use broad cleanup commands to diagnose an unexplained failure. A reset can make the next run pass while erasing the evidence needed to understand the previous one. Export the synthetic identities and relevant classified records first.

Separate three questions when diagnosing locally. Can the application reach the service? Is the correct schema present? Can an accepted operation recover after interruption? Use the same questions when switching to managed services.

## Exercise and worked reasoning

Start the dependencies, create synthetic data through the eventual application, stop the application and restart it without resetting volumes. The cases and pending operations should remain discoverable.

Then repeat with a fresh isolated project name. Its empty volumes should not inherit the previous case. This distinguishes process restart, durable storage and environmental isolation. The Azure chapters preserve those distinctions while replacing local infrastructure with managed services.

[Book contents](../CONTENTS.md) · [Previous chapter](27-integrating-verifiable-evidence-into-business-workflows.md) · [Next chapter](29-mapping-the-reference-architecture-to-azure.md)
