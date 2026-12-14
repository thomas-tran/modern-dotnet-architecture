# Companion exercises and design decisions

Start with the [eligibility lab](../guide/01-onboarding-eligibility.md) to run ServiceMind on your computer. The self-contained lessons let you test a particular rule or failure. The design walkthroughs show how to trace and test a wider workflow in your own application.

## What you can try

| Area | Exercise | What it covers |
| --- | --- | --- |
| .NET and Sinew | Advisory eligibility over HTTP, including synthetic caller denials | .NET 10, Sinew 1.0.0-rc.2 and the documented Windows x64 publishing toolchain |
| Decisions and delivery | Pure C# policy and Python standard-library models of transaction and duplicate handling | SQLite in the persistence lessons |
| AI and onboarding | Candidate validation, permitted retrieval and task accounting | Synthetic fixtures and a separate optional local runner setup |
| Digital trust | .NET issuer, holder and verifier, disclosure digest and local challenge acceptance | SdJwt.Net 1.0.10 in the printed JIT lesson; RFC 9901 profile with key binding required by ServiceMind |
| Cloud and performance | Local dependency recipe, Bicep messaging foundation, response parity and recorded eligibility startup | Locally compiled Azure foundation; complete cloud workflow remains a design walkthrough |

Use the [companion source](https://github.com/thomas-tran/modern-dotnet-architecture) for the sample application, test scripts and recorded measurements.

## Follow the sender into the receiver

The [Chapter 14 producer](chapters/14-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 15 consumer](chapters/15-idempotency-inboxes-and-duplicate-delivery.md) share a disposable SQLite file. Save the two scripts in the same exercise directory and run them in order with the same new filename. Keep the producer helper beside the consumer because it imports the transaction function. The second lesson processes the exact messages saved by the first.

To repeat, choose another fresh filename. The scripts preserve their result for inspection and refuse to silently reset it. The model tests local relationships between records. The wider PostgreSQL, RabbitMQ and provider histories are design walkthroughs until exercised in their application integrations.

## Verify selected evidence and messaging configuration

[Chapter 26](chapters/26-verifying-contractor-credentials.md) provides a .NET 10 exercise with synthetic issuer and holder keys. Copy the companion's NuGet.Config into the exercise directory, save the C# listing as CredentialLesson.cs and run it using the printed command. The valid presentation withholds the score. Wrong challenge, wrong audience and changed disclosure are rejected. The separate Python lesson models one-time local acceptance after verification.

The [Azure messaging files](../infra/azure/README.md) match Chapter 30's Bicep and manual preview example. Compilation checks the template. A complete deployment still needs the application hosts, data adapters and actual allowed and denied identity tests. Use the chapter's boundaries when interpreting the example.

## Architecture decision index

An architecture decision record captures the context, alternatives, choice and conditions that would justify revisiting it. The [canonical architecture](REFERENCE-ARCHITECTURE.md) is the source for the decision records. Use this index to reach the discussion around each choice.

| Decision | Read the rationale |
| --- | --- |
| Organise a greenfield application around capabilities | [Chapter 4](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) and [Chapter 8](chapters/08-designing-a-modular-monolith.md) |
| Apply dependency inversion selectively | [Chapter 7](chapters/07-combining-vertical-slices-with-clean-architecture.md) |
| Preserve approval and outgoing duties together | [Chapter 14](chapters/14-reliable-messaging-with-the-transactional-outbox.md) |
| Constrain AI interpretation and tool authority | [Chapter 20](chapters/20-designing-structured-and-deterministic-ai-integrations.md) and [Chapter 23](chapters/23-governing-agent-identity-capabilities-and-human-approval.md) |
| Accept selected external training evidence | [Chapter 26](chapters/26-verifying-contractor-credentials.md) |
| Qualify cloud hosting and runtime performance independently | [Chapter 29](chapters/29-mapping-the-reference-architecture-to-azure.md) and [Chapter 35](chapters/35-measuring-application-and-workflow-performance.md) |

## Corrections

When reporting an error, identify the edition, chapter, figure or listing, and the observed behaviour. Include tool and package versions for an executable example. Use synthetic data when showing a failure. [Companion repository](https://github.com/thomas-tran/modern-dotnet-architecture)
