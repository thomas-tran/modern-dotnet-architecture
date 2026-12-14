# Chapter 23. Governing agent identity, capabilities and human approval

Priya authorises the onboarding assistant to look up one case for a status update. The next time she opens the conversation, the assistant tries to approve that case. Which part of the application can tell that this is a tool call made on Priya's behalf rather than a decision she made herself?

**Agent identity** identifies the software actor making a tool call. **Delegation** associates that actor with a user and permitted purpose. A **capability** describes an allowed action over a scope. **Revocation** removes permission before a previously issued grant would otherwise expire.

These concepts belong to the server's authority model. A model chooses a tool and arguments, but application code establishes who is calling and what that call may do. This chapter develops the boundary for ServiceMind's proposed status assistant. The current lab demonstrates a narrower synthetic agent denial.

## Distinguish a role from a scoped grant

A **role** groups permissions associated with a responsibility, such as reviewer. A **grant** records permission for a particular actor, operation and scope under stated conditions. A manager role does not necessarily permit every case. A status-read grant for R42 does not permit R43.

For the reference tool, resolve the trusted agent identity before reading arguments. Resolve its delegation and grant from the application's trusted authority. Then locate R42 within the trusted tenant and evaluate both the agent's scope and the delegating user's current rights. Each step can narrow the permission.

A **bearer token** can be used by a party that possesses it under its protocol. A key-bound token adds proof involving a holder key. Neither representation independently decides which business operation the application permits. Choosing a token format is downstream of the authority model.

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
    R-->>S: Permitted scoped facts
    S-->>A: Limited status projection
    A-->>M: Return permitted status
    M->>A: Approve R42
    A->>S: Dispatch with same agent identity
    S-->>A: Denied before approval handler
    A-->>M: Return documented denial
```

*Figure 23.1. The adapter retains actor identity across tools. A different tool name cannot convert the agent into its human owner.*

The policy should be tested through direct tool invocations, including arguments the model would normally avoid. A prompt-level instruction can improve usability. It does not establish server-side enforcement.

## Give the status assistant a stopping rule

Maya asks whether her database is ready. The assistant can read the current permitted status for R42 and explain the next action. Suppose the status lookup is unavailable. Repeating the lookup indefinitely cannot tell Maya whether the provider has already created the database. An unrelated write tool would take the assistant outside its purpose.

A **run budget** is a limit on how much work one assistant request may attempt. For a first experiment, give the status assistant one normal lookup and, if the authority checks still pass, one retry for a transient failure. A transient failure is an interruption that may clear without changing the request, such as a temporary connection failure. After the budget is exhausted, return a message that status could not be verified and offer the normal case link or support path.

| Tool result | What the assistant can say | What the application records |
| --- | --- | --- |
| Permitted status read returns Awaiting fulfilment. | The case is waiting for allocation. | The permitted case ID, tool outcome and status version used in the reply. |
| A temporary read failure recovers on the retry. | Explain the result of the successful read. | Both attempt outcomes and the result used in the reply. |
| The grant is revoked before the retry. | Status is unavailable through the assistant. | The authority failure and the stopped attempt. |
| The provider was never queried within this tool's permissions. | Explain the last permitted status and its limits. | The projection version, without adding an invented provider result. |

Test the budget with a fake status tool that always times out. Count attempted reads, confirm that the assistant returns a useful stopping outcome and inspect the database and provider records for unexpected effects. Then revoke the grant between attempts. That checks the authority decision at the retry boundary, where a test of the first call alone would miss it. The budget above is a sample test policy. Derive your own limit from the cost and expected duration of the tool. [Multi-Agent AI Engineering](https://www.packtpub.com/en-in/product/multi-agent-ai-engineering-9781806690879)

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

The running eligibility query declares user callers and a reviewer policy. An agent caller is denied even while ActingFor identifies the manager. The resource-specific status tool would need its own explicit access declaration and resource authorisation.

Sinew trusts the caller context supplied by application code. An internal route without Access in the pinned release is not equivalent to a universal deny rule. Review the actual declaration and adapter behaviour. [Pinned access semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/security/access.md)

The route manifest can make a widening of declared caller kinds visible in CI. It does not prove the correctness of arbitrary grant lookups or resource policies. Keep negative behavioural tests alongside declaration review.

## Decide whether a token helps

A local application can store and evaluate grants directly. Cross-service delegation may benefit from a signed capability representation with an **audience**, the intended recipient, plus expiry and constrained scope. That adds key management, replay and revocation requirements.

The SD-JWT .NET project's AgentTrust packages are identified as preview in its maturity documentation. Keep such an experiment separately qualified from the stable core credential exercise. SD-JWT selective disclosure and agent authorisation address different trust questions even if one implementation uses related token machinery. [Maturity matrix](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/main/MATURITY.md)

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

## Work a retained conversation through revocation

An assistant conversation can outlive a permission. Priya reads R42 through an agent at 09:00. At 09:05 Sarah revokes that agent grant. At 09:06 the same conversation asks for status again.

The server must evaluate the new call according to its revocation promise. The model's memory of a prior successful read is not current authority. An older tool description listing ReadStatus is also insufficient. A current denial should prevent returning a fresh protected projection.

Previously disclosed information cannot be made unseen. This is a limit on any read permission, whether exercised by a browser or an agent. Minimise the projection at the original read and choose appropriate conversation retention. Revocation stops future permitted access under its defined freshness rules.

## Walk the server test before the model test

1. **Construct a permitted direct call.** Use the synthetic agent fixture and a narrowly scoped status grant in the future adapter test.
2. **Change only the resource.** Request R43. Require denial or the documented non-disclosing response.
3. **Change only the operation.** Invoke approval while preserving agent caller kind. Require zero decisions and zero allocation obligations.
4. **Forge authority arguments.** Supply another tenant or owner in the tool body. Confirm the trusted context remains unchanged.
5. **Revoke the grant.** Repeat the earlier permitted call within the same retained session.
6. **Inspect audit evidence.** It should identify the actual agent, delegating user, resource and classified policy outcome.

After those server tests, evaluate the model's choice of tools and explanation of denials. This second layer measures usefulness and behaviour. It cannot replace the direct authority tests.

## Limit delegated recovery as carefully as delegated reading

An operator assistant may eventually request reconciliation of O7. That is stronger than reading status because it can schedule work or contact a provider. Give it a separate operation and grant, with an explicit permitted state and audit trail.

A reconcile tool should preserve the original operation identity and terms. It should not accept arbitrary provider commands from generated text. If current state shows cancellation, reconciliation may discover a resource and schedule targeted release. The tool's name cannot be used to bypass that state policy.

The design remains useful without a preview token package. A local grant store can establish the first reference boundary. A later AgentTrust experiment can evaluate portable constrained delegation under its own maturity and compatibility evidence. Keep its results separate from the stable SD-JWT training-credential path in Part V.

## Exercise and worked reasoning

Give the assistant R42 status access. Attempt R43, a different tenant, approval, an expired grant and a call after revocation. Require that denied calls return no protected projection and produce no durable decision.

Now design a separate grant for an operator tool that requests reconciliation of O7. Name who can delegate it, the case state it requires and what the audit record must show.

[Book contents](../CONTENTS.md) · [Previous chapter](22-building-an-event-driven-ai-onboarding-agent.md) · [Next chapter](24-designing-identity-and-authorisation-boundaries.md)
