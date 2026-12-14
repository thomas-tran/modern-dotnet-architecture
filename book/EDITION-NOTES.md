# Edition notes and decision index

The ServiceMind examples use three levels of evidence. An application lab exercises a published binary. A teaching model demonstrates one relationship in a self-contained fixture. A design walkthrough specifies the observations needed when qualifying an integration. The [reading guide](READING-GUIDE.md) explains how to use each kind.

## Companion and verification scope

| Area | Reader can reproduce | Scope |
| --- | --- | --- |
| .NET and Sinew | Advisory eligibility over HTTP, including synthetic caller denials | .NET 10, Sinew 1.0.0-rc.2 and the documented Windows x64 publishing toolchain |
| Decisions and delivery | Pure C# policy and Python standard-library models of transaction and duplicate handling | SQLite in the persistence lessons |
| AI and onboarding | Candidate validation and task accounting | Synthetic fixtures and a separate optional local runner setup |
| Digital trust | Disclosure digest illustration and challenge acceptance walkthrough | RFC 9901 design profile with key binding required by ServiceMind |
| Cloud and performance | Local infrastructure recipe, response parity and the measured eligibility startup exercise | Azure reference topology and qualification plan |

The [exemplar exercise guide](EXEMPLAR-REVIEW.md) identifies the exact runnable listings and verification commands. [Implementation milestones](../ROADMAP.md) track the full workflow and its outstanding evidence.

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
