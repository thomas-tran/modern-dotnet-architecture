# Chapter 23. Governing agent identity, capabilities and human approval

**Manuscript draft · Proposed design and exercise**

The assistant wants to explain R42's pending status. It asks for a tool that reads the case. The same runtime could also ask to approve R42, especially if the requester says approval was already granted. ServiceMind needs a server-side answer to both calls.

## The design

An agent differs from a classifier because it can select an operation. The adapter establishes an agent identity and associates a user, tenant, allowed tools and resource scope with the session. If the caller is acting for a manager, capture that relationship without upgrading the caller kind.

Use Sinew access rules to make the permitted operation explicit. Apply the resource rule to the selected ticket and check that the user's own permissions are still valid. Keep registration and revocation with the application and identity integration. Delegated capability tokens may help a later cross-service experiment. The [SD-JWT .NET maturity guide](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/main/MATURITY.md) identifies AgentTrust packages as preview.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Agent runtime
    participant B as Trusted tool adapter
    participant C as Sinew pipeline
    participant D as Request slice
    A->>B: Read R42
    B->>C: Dispatch with verified agent context
    C->>D: Authorise ticket and user scope
    D-->>A: Limited status
    A->>B: Approve R42
    B->>C: Dispatch as same agent
    C-->>A: Denied approval
```

*Figure 23.1. The adapter keeps the actor fixed. The read tool receives a limited view, and approval stops at the application boundary.*

## Walk through the steps

1. **Register ownership.** Associate the agent configuration with an accountable owner, tenant and allowed purposes. Keep a lifecycle record so operators can disable the integration.

2. **Authenticate the entry.** Establish the user and agent through trusted context. A model-supplied user ID, capability or tenant in the tool payload cannot create authority.

3. **Constrain scope.** Expose a typed read tool limited to the intended request. Return small fields such as status and permitted next action.

4. **Reject unapproved tools.** Declare approval for authorised human callers. An attempted approval from the agent must stop before the handler. Test the permission on the server, independent of what tools the model can see.

5. **Revoke and inspect.** Disable the agent or remove the resource grant. Retry with the same session. Require a denial on the next policy evaluation and record enough information to audit the result without logging ticket contents.

### Write the capability as a resource rule

The tool description says “Read a permitted request status.” The server rule constrains this call to tenant Inventory, the signed-in user's current rights and request R42. R43 is rejected even if it belongs to the same tenant. Approval is rejected even if the owner is Priya. After revocation, a repeat of the same read is denied before returning a cached body. Exercise these cases with direct tool calls. Model compliance is a useful usability observation, but cannot be the evidence for server-side authority.

## Exercise and expected evidence

Test a valid read of R42, a read of R43, an approval attempt while acting for Priya and a repeated read after revocation. Include a test where an input field claims a different tenant. Confirm only the intended resource can appear in tool output. Review widening of declared caller kinds against a route manifest when the CI gate is available.

## Trade-offs and limits

A short-lived capability reduces exposure if an integration is compromised. Expiry alone does not define the desired reaction to immediate revocation. Decide whether caches are acceptable and how failures of the authority service should behave. Keep the optional preview integration outside the main local lab.

## Carry the decision forward

Part V introduces external evidence while keeping the same checks for authority and resource scope.

[Book contents](../CONTENTS.md) · [Previous · 22. Building an event-driven AI onboarding agent](../CONTENTS.md) · [Next · 24. Designing identity and authorisation boundaries](24-designing-identity-and-authorisation-boundaries.md)
