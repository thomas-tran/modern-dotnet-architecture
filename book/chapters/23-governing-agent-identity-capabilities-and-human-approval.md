# Chapter 23. Governing agent identity, capabilities and human approval

**Agent identity** identifies the software actor making a tool call. **Delegation** associates that actor with a user and permitted purpose. A **capability** describes an allowed action over a scope. **Revocation** removes permission before a previously issued grant would otherwise expire.

These concepts belong to the server's authority model. A model chooses a tool and arguments, but application code establishes who is calling and what that call may do. This chapter develops the boundary for ServiceMind's proposed status assistant. The current lab demonstrates a narrower synthetic agent denial.

## Define the actor without borrowing the user's identity

An assistant acting for Priya remains an agent. The application records both the actor and the relationship to the user. Substituting Priya's human caller kind would erase the distinction used to restrict approval.

A trusted entry adapter authenticates the session or workload and constructs caller context. The model's payload cannot establish a tenant, owner, role or capability by naming it. A tool argument is input to validate.

For the first tool, permit a read of one case status. The resource scope is R42 in Inventory, subject to the user's current rights. The returned projection contains status and an allowed next action. Approval remains a human operation.

## Calculate effective permission

Think of effective scope as the intersection of the tool's declared operations, the agent grant, the delegating user's current authority and the resource's current access policy. Any one can be narrower.

| Check | Example denial |
| --- | --- |
| Tool declaration | Agent calls ApproveRequest. |
| Grant | Read grant covers R42, but arguments identify R43. |
| User authority | Priya's assignment has been removed. |
| Resource policy | Case belongs to another tenant. |
| Grant lifecycle | Agent registration is revoked or expired. |

An allow result at one level does not bypass the others. A valid signature on a capability token can prove integrity and key possession under its protocol, while the application still evaluates current policy.

## Trace the server boundary

```mermaid
sequenceDiagram
    participant M as Model runtime
    participant A as Trusted tool adapter
    participant S as Sinew operation
    participant R as Resource policy
    M->>A: Read status for R42
    A->>A: Establish fixed actor and delegation
    A->>S: Dispatch typed query
    S->>R: Check current user, grant and case scope
    R-->>M: Limited status through adapter
    M->>A: Approve R42
    A->>S: Dispatch with same agent identity
    S-->>M: Denied before approval handler
```

*Figure 23.1. The adapter retains actor identity across tools. A different tool name cannot convert the agent into its human owner.*

The policy should be tested through direct tool invocations, including arguments the model would normally avoid. A prompt-level instruction can improve usability. It does not establish server-side enforcement.

## Walk through registration and revocation

1. **Register accountability.** Associate the agent configuration with an owner, tenant, permitted purpose and allowed tools.
2. **Authenticate entry.** Use a trusted identity mechanism and reject a model-supplied actor override.
3. **Bind scope.** Create a grant for the intended resource and operation, with explicit expiry and revocation policy.
4. **Invoke a permitted read.** Check both the grant and the delegating user's current rights.
5. **Attempt forbidden work.** Call approval while acting for Priya. Require denial and zero approval effects.
6. **Revoke the grant.** Repeat the same read using the retained session. Verify the documented next-call behaviour.
7. **Inspect the audit trail.** Retain identities and reasons sufficient to explain the decision without copying sensitive tool output.

Immediate revocation needs a current authority check or a cache policy that meets that promise. A short expiry reduces exposure but does not establish immediate revocation.

## Use Sinew declarations deliberately

The running eligibility query declares user callers and a reviewer policy. An agent caller is denied even while ActingFor identifies the manager. The resource-specific status tool would need its own explicit access declaration and resource authorization.

Sinew trusts the caller context supplied by application code. An internal route without Access in the pinned release is not equivalent to a universal deny rule. Review the actual declaration and adapter behaviour. [Pinned access semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/security/access.md)

The route manifest can make a widening of declared caller kinds visible in CI. It does not prove the correctness of arbitrary grant lookups or resource policies. Keep negative behavioural tests alongside declaration review.

## Decide whether a token helps

A local application can store and evaluate grants directly. Cross-service delegation may benefit from a signed capability representation with audience, expiry and constrained scope. That adds key management, replay and revocation requirements.

The SD-JWT .NET project's AgentTrust packages are identified as preview in its maturity documentation. Keep such an experiment separately qualified from the stable core credential exercise. SD-JWT selective disclosure and agent authorization address different trust questions even if one implementation uses related token machinery. [Maturity matrix](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/main/MATURITY.md)

## Design the audit record for a delegated call

Record the actual agent identity, delegating account, tool, resource, policy outcome and correlation identity. Preserve enough grant metadata to explain which authority was evaluated at that instant.

Avoid recording only the human owner. That would make a later investigation unable to distinguish a manager action from a delegated model-selected operation. Equally, recording only the agent loses the user relationship that constrained its scope.

The audit projection must be appropriately protected. Grant identifiers and operation histories can reveal sensitive relationships even when ticket text is absent. An audit trail is another application surface with its own access policy.

## Make failure of the authority service explicit

If a current grant lookup is required and the authority store is unavailable, the adapter needs a documented response. Falling back to a previously permissive result can violate an immediate revocation promise.

A short-lived cached grant may be acceptable under a different promise, but name its freshness interval and exposure. Do not let an unexamined cache turn a next-call revocation test into a probabilistic result.

The failure can leave the user's case intact while refusing the tool call. An assistant should explain that it cannot currently verify permission and offer an appropriate human path, rather than inventing the requested status.

## Review tool discovery and tool execution separately

The list of tools shown to a model can reduce accidental requests for forbidden operations. Execution policy still needs to check the actual call because a client can invoke a route directly or retain an older tool description.

Test the server with constructed arguments that claim another tenant, owner or role. Those fields should be rejected or ignored according to the contract, while the trusted caller remains fixed. A model's compliance with its tool description is useful behavioural evidence; the direct negative test establishes the application's access boundary.

## Exercise and worked reasoning

Give the assistant R42 status access. Attempt R43, a different tenant, approval, an expired grant and a call after revocation. Require that denied calls return no protected projection and produce no durable decision.

Then allow an operator tool to request reconciliation of O7. That is a stronger capability than reading status. Define who may delegate it, what current state it checks and how its effect is audited. Avoid widening the read grant into an unrestricted administration tool simply because both operations appear in one assistant conversation.

[Book contents](../CONTENTS.md) · [Previous chapter](22-building-an-event-driven-ai-onboarding-agent.md) · [Next chapter](24-designing-identity-and-authorisation-boundaries.md)
