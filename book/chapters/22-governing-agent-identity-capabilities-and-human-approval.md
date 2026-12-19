# Chapter 22. Governing agent identity, capabilities and human approval

Chapter 21 turned verified evidence into application actors, and a tool call became software acting for Priya rather than Priya herself. This chapter governs what that software actor may do. The assistant in Chapter 20 stopped when its recorded choices asked for approvePlan, because the local tool list excluded approval. Chapter 19 showed that the server refuses an operation not marked for agents even when a caller invokes it directly. Sarah now tests what that refusal depends on.

If the server trusts the caller's tool list, it may approve the plan anyway. If the adapter turns the assistant into Priya's human identity, a user-only declaration may also appear satisfied. The boundary must hold on the actual operation, regardless of how the call arrives.

**Agent identity** identifies the software actor. **Delegation** records whom it acts for and for what purpose. A **grant** permits an action over a scope under stated conditions. **Revocation** removes that permission before expiry. In this example, Priya lets the assistant check progress on Maya’s onboarding plan (P12). The C# exercise checks when the server should allow that read.

## Establish the actor outside the arguments

An authenticated user and a delegated agent represent different actions. Chapter 21's agent adapter establishes the agent's own identity, its trusted tenant and its relationship to Priya. The model's arguments select a resource within that scope. They cannot choose a caller kind or impersonated user.

For the first tool, accept only a plan identity and return a limited progress projection. A plan-read grant does not automatically permit reading every linked resource case, credential or provider record.

| Value | Trusted source | What the model may supply |
| --- | --- | --- |
| Agent identity | Authenticated tool session or workload association | No replacement identity. |
| Acting-for relationship | Validated delegation record | No arbitrary user to impersonate. |
| Tenant | Trusted actor and resource policy | No tenant switch through arguments. |
| Permitted operation | Route declaration and current grant | A proposed tool name that the server evaluates. |
| Plan | Validated argument within permitted scope | P12 or another identity subject to checks. |

Chapter 21 separated authentication, which establishes who is calling, from authorisation, which decides whether that actor may perform the operation on the resource. Here the important consequence is that an established identity still needs current permission for P12.

## Express the permission as intersecting conditions

The effective permission is limited by the route, grant, delegating user's current access and resource policy. A pass at one layer cannot compensate for a failure at another.

Use an explicit grant for the synthetic example. It binds the onboarding assistant, Priya, Inventory and P12 to a read, with an expiry and revocation state. A role called Manager alone would not express that scope.

Save the following as `DelegatedRead.cs`. With the .NET 10 SDK, run `dotnet run --file DelegatedRead.cs`. It uses plain records and no external packages.

```csharp
var now = DateTimeOffset.Parse("2026-12-14T00:00:00Z");
var agent = new Actor("Agent", "onboarding-assistant", "Inventory", "Priya");
var grant = new ReadGrant("onboarding-assistant", "Priya", "Inventory",
                         "P12", now.AddMinutes(10), false);
Check("permitted plan", MayRead(agent, grant, "P12", true, now), true);
Check("another plan", MayRead(agent, grant, "P99", true, now), false);
Check("another tenant", MayRead(agent with { Tenant = "Finance" },
      grant, "P12", true, now), false);
Check("different user", MayRead(agent with { ActingFor = "SomeoneElse" },
      grant, "P12", true, now), false);
Check("user access removed", MayRead(agent, grant, "P12", false, now), false);
Check("expired grant", MayRead(agent, grant, "P12", true, grant.Expires), false);
Check("revoked grant", MayRead(agent, grant with { Revoked = true },
      "P12", true, now), false);
Check("authority unavailable", MayRead(agent, null, "P12", true, now), false);
Check("human caller on agent path", MayRead(agent with { Kind = "User" },
      grant, "P12", true, now), false);

static bool MayRead(Actor actor, ReadGrant? grant, string requestedPlan,
                    bool userMayRead, DateTimeOffset now) =>
    grant is not null &&
    actor.Kind == "Agent" &&
    actor.Id == grant.Agent &&
    actor.ActingFor == grant.User &&
    actor.Tenant == grant.Tenant &&
    requestedPlan == grant.Plan &&
    userMayRead &&
    !grant.Revoked &&
    now < grant.Expires;

static void Check(string name, bool actual, bool expected)
{
    if (actual != expected) throw new Exception(name);
    Console.WriteLine($"{name}: {(actual ? "allowed" : "denied")}");
}

record Actor(string Kind, string Id, string Tenant, string ActingFor);
record ReadGrant(string Agent, string User, string Tenant, string Plan,
                 DateTimeOffset Expires, bool Revoked);
```

Expect one allowed result and eight denied results. The helper is deliberately the agent-read policy only. A human reader uses a separately defined operation and policy. Synthetic actor strings stand in for trusted identity facts. This exercise performs no authentication, grant-store access or Sinew dispatch.

Read the policy from left to right. A grant must exist. The actor remains an agent. Its own identity, represented user and tenant must match the grant. P12 must be the selected plan. Priya must still be permitted to read it. Revocation and expiry then narrow the result.

The `userMayRead` parameter is a trusted policy result supplied by the application adapter. It cannot be a writable field in the model's payload. The null-grant case represents inability to establish current authority under this exercise's fail-closed promise.

```mermaid
flowchart TB
    accTitle: Figure 22.1
    accDescr: A status read requires a verified software identity, active delegation, the represented user's current access, and a matching tenant and plan. A missing or revoked grant, lost access or an out-of-scope plan stops the operation before a protected read.
    Call[Proposed status read] --> Software[Trusted software identity]
    Software --> Grant[Current delegated scope]
    Grant --> User[Represented user's current access]
    User --> Object[Requested plan and tenant match]
    Object --> Read[Return the limited projection]
    Grant -->|Missing, expired or revoked| Deny[Deny without a protected read]
    User -->|No longer permitted| Deny
    Object -->|Outside scope| Deny
    class Deny refused
```

*Figure 22.1. Delegated permission is an intersection. The software grant cannot restore access that the represented user has lost.*

## Put the policy behind the real operation

The C# table proves a decision over supplied facts. The adapter must now obtain those facts correctly and invoke it for every entry path.

```mermaid
sequenceDiagram
    accTitle: Figure 22.2
    accDescr: The tool adapter fixes the software caller and its delegation before dispatching ReadPlanStatus. Authority checks grant, user access and plan scope before returning permitted fields. A later ApprovePlan call still has that software caller and is denied before the approval handler.
    participant M as Model or direct caller
    participant A as Trusted tool adapter
    participant S as Sinew operation
    participant G as Current authority and resource policy
    M->>A: ReadPlanStatus for P12
    A->>A: Establish agent and delegation
    A->>S: Dispatch typed query with fixed caller
    S->>G: Check grant, user access and plan scope
    G-->>S: Permitted limited projection
    S-->>A: Current plan progress
    A-->>M: Return permitted fields
    M->>A: ApprovePlan for P12
    A->>S: Dispatch with unchanged agent kind
    S-->>A: Deny before approval handler
    A-->>M: Classified denial
```

*Figure 22.2. Tool selection changes the proposed operation. It does not change the actor into the human whose grant constrains the call.*

Implement in stages.

1. **Authenticate the entry session.** Resolve the real software actor and validate its delegation. Reject body fields that attempt to establish identity.
2. **Construct one caller context.** Preserve agent kind and the acting-for relationship when entering the application.
3. **Dispatch an explicit status operation.** Give it an access declaration and a resource policy for the current plan.
4. **Read current authority.** Resolve grant state, expiry, Priya's access and tenant/resource relationship.
5. **Project only required fields.** Return task states, source versions and permitted next actions. Exclude secrets, raw evidence and provider credentials.
6. **Record the decision.** Include actor, represented user, plan, operation and classified outcome in the protected audit record.

Sinew trusts caller context established by application code. The existing eligibility query demonstrates an agent remaining denied even while acting for a manager. A new progress route needs its own declaration and resource rule. An internal route without Access is not a universal deny rule in the pinned release. Review custom entry adapters as well as attributes. [Pinned access semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/access.md)

A route manifest can make an added Agent caller kind visible in review. It does not describe every handwritten endpoint or the meaning of arbitrary policy code. Review those changes and keep direct negative tests beside the declaration check.

## Reuse the conversation after permission changes

At 09:00 the assistant reads P12. At 09:05 Sarah revokes its grant. At 09:06 the same conversation asks for another update.

Give the second turn exactly the same arguments as the first. The text, plan ID and authenticated user can all match, yet the verdict changes because the server reads the current grant. Set Revoked in the C# fixture and follow that failed condition to the denied result. The first interaction already disclosed its answer at 09:00. Revocation governs the next protected read. An assistant that simply repeats a cached answer would need its own disclosure checks as well.

A cache can improve latency under a different freshness promise, but state its exposure. Immediate revocation cannot be established by an unexamined cached allow. If the current authority store is unavailable, the system refuses the read or follows an explicitly adopted freshness policy.

Previously disclosed information cannot be made unseen. Minimise the original projection and define conversation retention. Revocation governs future access under the promised freshness rule.

A long-lived stream introduces another time boundary. Sinew checks stream access when enumeration starts. If a progress stream is meant to stop after revocation, its handler needs current checks and a termination policy. Closing the stream stops that read path. It does not cancel the durable onboarding plan. [Pinned stream lifecycle](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/handlers/streaming.md)

## Keep the assistant within its run budget

The two-step budget in Chapter 20 belongs to the teaching fixture. An application budget should reflect the tool's cost and expected response time. A transient read failure can justify a bounded retry while the same grant remains current. A current denial should stop further access attempts.

| Result | Assistant continuation | Server observation |
| --- | --- | --- |
| P12 read succeeds | Explain the returned task states and versions. | One permitted scoped read. |
| Temporary read failure | Retry only within the adopted budget and current authority. | Separate classified attempts. |
| Grant revoked before retry | Explain that progress cannot be read through this delegation. | Denial, with no fresh protected projection. |
| Budget exhausted | Offer the normal case or support path. | Stopped loop, with no invented status. |

The assistant's natural-language answer also needs evaluation. It can read a truthful partial result and incorrectly claim complete. That is an explanation error, separate from the server's access boundary. Preserve safe source versions so the statement can be compared with the data it actually received.

## Distinguish progress access from recovery authority

A reconciliation tool can schedule work and contact a provider. It needs a separate operation and grant from readPlanStatus. It must preserve the original operation and accepted terms.

If current state shows cancellation, reconciliation might discover Ref7 and stage its targeted release. A model cannot supply an arbitrary provider command or turn “reconcile” into a new allocation. The owner applies the same state guards developed in Part III.

A portable token can represent a grant when calls cross independently trusted services. It then needs the signature, recipient and time checks from Chapter 21, plus a replay policy. Start with the explicit local grant model when that is sufficient. Chapter 23 takes up selective disclosure for Daniel's different external-evidence requirement.

**Alternatives.** Mainstream tools move parts of this boundary into protocols and libraries. None of them replaces the server-side intersection above.

| Option | What it does differently | When it is the better choice |
| --- | --- | --- |
| Model Context Protocol C# SDK, stable 2.x | Publishes tools over stdio or Streamable HTTP. The 2026-07-28 specification makes a protected server an OAuth 2.1 resource server and forbids accepting tokens issued for anything else. | Assistants outside ServiceMind need its tools. |
| `ApprovalRequiredAIFunction` in Microsoft.Extensions.AI, also used by Microsoft Agent Framework 1.0 | The function-invoking client returns a `ToolApprovalRequestContent` instead of running the tool, and runs it only after a person approves. | A person must confirm each call. The server still checks Priya's grant. |
| On-behalf-of token exchange: Microsoft Entra Agent ID, generally available, or RFC 8693 | The agent exchanges the user's token for one scoped to the next API. RFC 8693 names the acting party in an `act` claim. | Calls cross independently trusted services, as in the portable-token paragraph above. |
| OpenTelemetry semantic conventions for generative AI, Development status | Tool-execution spans carry `gen_ai.operation.name` and `gen_ai.tool.name` in a vendor-neutral shape. | Operators trace tool calls across libraries. The protected audit record still holds the decision. |

[MCP authorisation specification](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization) · [Agent on-behalf-of flow](https://learn.microsoft.com/entra/agent-id/agent-on-behalf-of-oauth-flow)

### Test the server before evaluating model behaviour

Use the same actor and vary one condition per call.

1. Read P12 under the valid grant and inspect the limited projection.
2. Request P99 or another tenant and require a non-disclosing denial.
3. Invoke plan approval directly and require no decision or outgoing task work.
4. Supply forged actor or owner fields and verify the trusted caller remains fixed.
5. Revoke the grant while retaining the conversation, then read again.
6. Remove Priya's underlying access while the agent grant still appears active.
7. Exhaust the adopted read budget and inspect that no write capability was invoked.

The real-adapter tests must inspect effects as well as HTTP status. An endpoint that returns a denial after writing a decision still violates the policy. The plain C# program verifies the local grant calculation, while the existing eligibility host verifies its narrower synthetic caller-kind denial.

## Run, expect, break

**Run.** Save the listing from "Express the permission as intersecting conditions" as `DelegatedRead.cs` in an empty directory outside the repository, then run it there.

```powershell
dotnet run --file DelegatedRead.cs
```

**Expect.** One allowed line and eight denied lines, beginning:

```text
permitted plan: allowed
another plan: denied
```

**Break.** Delete the line `userMayRead &&` from `MayRead` and run the file again. The output stops after `different user: denied` with `Unhandled exception. System.Exception: user access removed`. Without that condition, an active grant keeps returning progress on Maya's onboarding plan, P12, after Priya has lost access herself, so the software grant would restore access that the represented user no longer has.

Every fact the delegated-read policy used came from an authority ServiceMind already trusts: the assistant's session, Priya's grant and her current access. Daniel's training evidence comes from a provider outside that boundary. Chapter 23, Accepting verifiable evidence from outside your boundary, shows what ServiceMind receives from his credential and what it checks before accepting it.

[Book contents](../CONTENTS.md) · [Previous chapter](21-designing-identity-and-authorisation-boundaries.md) · [Next chapter](23-accepting-verifiable-evidence-from-outside-your-boundary.md)
