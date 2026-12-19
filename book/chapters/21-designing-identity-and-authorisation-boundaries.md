# Chapter 21. Designing identity and authorisation boundaries

The assistant in Chapter 20 read the progress of Maya’s onboarding plan (P12), while approval stayed with a human reviewer. Its read check looked only at the plan ID and never asked who was calling. Every rule about what an assistant may do depends on that answer, so this chapter establishes the caller first and Chapter 22 builds the assistant’s grant on it. Priya lets the assistant read P12. Sarah now asks how the running application verifies who is calling, for whom, and with what access.

A browser session identifies Priya. A tool call identifies software acting for her. A background job identifies a worker. Daniel presents a training credential signed by an outside organisation. These inputs may all contain something called a subject or tenant, yet they establish different relationships.

**Authentication** establishes an accepted identity. **Authorisation** decides whether that identity may perform an operation on a resource. A **claim** is an assertion supplied by an identity or evidence source. **Trust** is a decision to accept that assertion for a specified purpose. The work in this chapter is to connect each assertion to the authority entitled to make it.

## Translate verified identities into application actors

A **principal** represents the authenticated actor and relevant verified claims. A **credential** is evidence used to establish an identity or another assertion. A signed token can be one credential. The application still needs to validate its protocol and map the result into its own accounts.

An **entry adapter** performs that translation. The browser adapter verifies the accepted session or access token. The agent adapter establishes the software's own identity and the user it acts for. A consumer adapter establishes its workload context under the configured transport and application policy.

Keep external subject identifiers qualified by their source. The same subject string from two issuers does not necessarily identify one person. Map the accepted issuer-and-subject relationship to a local account, then establish tenant membership through the application's policy.

| Fact needed by ServiceMind | Accepted authority | What the fact permits the application to conclude |
| --- | --- | --- |
| Priya's signed-in identity | Accepted authentication provider and validated session | This interaction is associated with Priya's account. |
| Inventory membership | Current membership policy | The account has the stated relationship to Inventory. |
| Reviewer assignment | Requests' local grant | Priya may attempt the specified review while its conditions hold. |
| Assistant delegation | Trusted tool identity and current grant | This software may perform a restricted action for Priya. |
| Worker identity | Validated workload identity and configured role | This component may perform its designated background operations. |
| Training completion | Accepted issuer and verified evidence | Daniel can satisfy one defined course prerequisite. |

A token that merely decodes as JSON establishes none of these relationships. Validate the signature, accepted issuer, intended recipient and relevant time conditions under the chosen authentication protocol. Then interpret the validated claims according to their purpose.

For Daniel, a genuine training credential is not a ServiceMind login and is not a manager assignment. For the worker, a valid service identity is not permission to manufacture Priya's decision.

## Put resource relationships behind the operation

The HTTP approval body contains an expected review revision. It does not need a writable actor, role or tenant.

```http
POST /requests/R42/approval HTTP/1.1
Content-Type: application/json

{"expectedRevision":2}
```

The trusted context supplies the caller. The resource lookup uses its permitted tenant scope. The operation then checks the review relationship and the pending revision.

For a simple authorised lookup, the storage boundary includes both partition and resource.

```sql
SELECT request_id, requester_id, team_id, review_revision, state
FROM requests.cases
WHERE tenant_id = @trusted_tenant
  AND request_id = @request_id;
```

This query is a design excerpt, not the full authorisation decision. It constrains what the operation can load. The application still checks the relationship between caller, requested action and returned case. A globally unique identifier is a reference, not a permission.

Microsoft's resource-based authorisation guidance distinguishes an entry declaration from a decision requiring the loaded resource. Use that distinction when designing the adapter and operation boundary. [Resource-based authorisation](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/resource-based?view=aspnetcore-10.0)

```mermaid
sequenceDiagram
    accTitle: Figure 21.1
    accDescr: An adapter verifies entry evidence and establishes the caller. Requests loads facts within the trusted tenant and checks the requested action and relationship. A permitted read returns limited fields. A permitted write goes through the commit guard. Hidden or forbidden resources receive a non-disclosing response.
    participant C as Browser, agent or worker
    participant A as Trusted entry adapter
    participant O as Requests operation
    participant D as Requests store
    C->>A: Present accepted identity evidence
    A->>A: Verify protocol and establish actor
    A->>O: Typed operation with fixed caller
    O->>D: Load case within trusted tenant scope
    D-->>O: Scoped resource facts
    O->>O: Check action and relationship
    alt Read permitted
        O-->>A: Minimal projection
    else Write permitted
        O->>D: Attempt guarded acceptance transaction
        D-->>O: Committed result or conflict
    else Hidden or forbidden
        O-->>A: Non-disclosing denial
    end
    A-->>C: Map the public response
```

*Figure 21.1. Adapters establish actors, while resource owners determine permitted effects. A valid entry identity does not bypass the resource or write guards.*

## Preserve the facts on which a write depends

There are three decisions in approval. May this kind of actor invoke approval? Is the caller assigned to review Maya’s database case? Do the reviewed terms and required local assignment still hold when the decision commits?

Follow Priya’s approval backwards from the proposed decision row. The reviewed revision comes from the page she saw. Her account comes from authentication. Her current assignment comes from the application record that controls review. Refreshing her login proves only one of those facts. If the assignment is withdrawn after the handler loads it, the write still needs the grant protocol described in Chapter 9. The SQLite exercise there tests the revision guard. The production adapter must also test a concurrent grant change.

An external directory introduces a separate freshness boundary. The local transaction cannot lock an outside provider's membership service. Choose the accepted freshness or authority protocol and explain its availability cost. A cached allow must not silently represent a stronger promise of immediate revocation.

The browser's old Approve button is not authority. After a conflict, return only what this caller may see. A reviewer who can still read R42 can be invited to reopen its current terms. An unrelated tenant should not receive the requester, duration or latest revision as part of a detailed refusal.

Keep reads narrow too. A plan status projection can report a training prerequisite is missing without returning Daniel's credential or examination score. Granting access to P12 does not automatically grant access to every linked record.

## Walk the same intention through three adapters

Use this as an implementation review for real identity integration. The eligibility host uses synthetic actors and does not authenticate production identities. The production profile of the companion host validates bearer tokens and applies these checks; Chapter 25 runs its verification script.

1. **List the incoming protocols.** Identify browser, tool and message-consumer entry paths. State which component verifies each credential.
2. **Define the application actor.** Include fixed actor kind, accepted local identity and tenant. When software acts for a person, retain that represented user separately. Chapter 22 builds the assistant's grant on it.
3. **Document source mappings.** Explain which validated fields establish the account and which authority supplies membership or assignment.
4. **Reject authority in ordinary input.** Supplying role=manager in a tool body must not change the established actor.
5. **Enter the same operation boundary.** A handwritten endpoint must not bypass the application's resource and state guards.
6. **Inspect the public result and effect.** A denied call must disclose no protected projection and create no approval or outgoing allocation.
7. **Repeat after a relationship changes.** Keep the session or conversation and remove the relevant assignment. Observe the documented freshness behaviour.

A broker message is not a saved browser session. The receiving worker executes under its own configured identity. The instruction identifies accepted business work, and the owner checks any prerequisites that must remain current. Forwarding a serialised user object cannot establish a freshly authenticated human.

### Test what a denial reveals

Compare a hidden case and an absent case under the chosen outward contract. Check fields as well as HTTP status. If both return 404 but one includes a current revision, existence and business information have still escaped.

Then test Maya reading her own request and attempting self-approval. She may be allowed to see the case and receive an understandable explanation of the forbidden action. That is different from exposing a cross-tenant case. Visibility and action permission should have separate, inspectable rules.

A cache must preserve those distinctions. Keying a status response only by R42 can return a projection created for another actor. Including identity and tenant helps, but membership changes still need a freshness rule.

## Decide where contractor evidence should come from

Internal training can often be checked through the organisation's authoritative system. The service can ask whether the course is current without introducing portable credentials.

Daniel is an external contractor. His accepted training provider already attests to completion, but ServiceMind does not need his score. A portable assertion can help when the parties need that issuer relationship and the holder can disclose only the necessary facts.

Compare three options.

| Source | Useful condition | Cost or limitation |
| --- | --- | --- |
| Internal directory | The organisation owns the assertion and current status. | Requires reliable account and course mapping. |
| Purpose-specific partner API | One issuer and a live integration can answer the needed question. | Availability and data-sharing depend on that service. |
| Selectively disclosed credential | The holder needs portable issuer-attested evidence with fewer revealed values. | Adds verification, holder/account association and lifecycle policy. |

Choose the simplest source that establishes the required fact. For Daniel’s separate database case (R84), the reference design uses a selectively disclosed completion assertion. It supplies eligibility evidence, while human approval and current execution authority remain independent decisions.

## Run, expect, break

**Run.** The listing below is a synthetic entry adapter. It receives a token that a protocol library has already validated, maps the issuer and subject to a local account, establishes tenant membership, and then asks the resource owner whether that actor reviews the case. Save it as `ActorBoundary.cs` in an empty directory outside the repository and run it there. It uses plain records and no packages.

```csharp
const string Workforce = "https://login.inventory.example";
const string Partner = "https://id.training-partner.example";
Account[] accounts = [new(Workforce, "a1", "priya"), new(Workforce, "b7", "maya")];
(string Account, string Tenant)[] members = [("priya", "Inventory"), ("maya", "Inventory")];
(string Tenant, string Case, string Reviewer)[] cases = [("Inventory", "R42", "priya")];

Check("Priya reviews R42", MayApprove(Establish(new(Workforce, "a1"), "Inventory"), "R42"), true);
Check("same subject, partner issuer", MayApprove(Establish(new(Partner, "a1"), "Inventory"), "R42"), false);
Check("unknown subject", MayApprove(Establish(new(Workforce, "zz"), "Inventory"), "R42"), false);
Check("Priya asks for Finance", MayApprove(Establish(new(Workforce, "a1"), "Finance"), "R42"), false);
Check("Maya approves her own case", MayApprove(Establish(new(Workforce, "b7"), "Inventory"), "R42"), false);
Check("case outside the tenant", MayApprove(Establish(new(Workforce, "a1"), "Inventory"), "R99"), false);

Actor? Establish(VerifiedToken token, string requestedTenant)
{
    var account = accounts.FirstOrDefault(a =>
        a.Issuer == token.Issuer &&
        a.Subject == token.Subject)?.Id;
    return account is not null && members.Contains((account, requestedTenant))
        ? new Actor(account, requestedTenant) : null;
}

bool MayApprove(Actor? actor, string caseId) =>
    actor is not null &&
    cases.Any(c => c.Tenant == actor.Tenant && c.Case == caseId && c.Reviewer == actor.Account);

static void Check(string name, bool actual, bool expected)
{
    if (actual != expected) throw new Exception(name);
    Console.WriteLine($"{name}: {(actual ? "allowed" : "denied")}");
}

record VerifiedToken(string Issuer, string Subject);
record Account(string Issuer, string Subject, string Id);
record Actor(string Account, string Tenant);
```

```powershell
dotnet run --file ActorBoundary.cs
```

**Expect.** Six lines. Only `Priya reviews R42: allowed` succeeds. The partner's token with the same subject string, the unknown subject, Priya's request for the Finance tenant, Maya's attempt to approve her own case and a case outside Inventory all end in `denied`.

**Break.** Delete the line `a.Issuer == token.Issuer &&` from `Establish` and run again. The output stops after the first line with `Unhandled exception. System.Exception: same subject, partner issuer`. The training partner's subject `a1` now maps to Priya's account, so a token from an organisation that never authenticated Priya approves Maya's request, R42. This is step 3 of the walkthrough: a subject means something only together with the issuer that assigned it. The production verification script makes related checks over HTTP: a reviewer token from an unknown client must receive 401, and an assistant acting for the contractor must receive 404 for the staff plan.

Daniel’s credential returns in Chapter 23. First, Chapter 22, Governing agent identity, capabilities and human approval, develops the assistant delegation from the first table: the grant Priya gives the assistant, how revocation reaches a conversation already under way, and why approval stays with a person.

[Book contents](../CONTENTS.md) · [Previous chapter](20-building-an-event-driven-ai-onboarding-agent.md) · [Next chapter](22-governing-agent-identity-capabilities-and-human-approval.md)
