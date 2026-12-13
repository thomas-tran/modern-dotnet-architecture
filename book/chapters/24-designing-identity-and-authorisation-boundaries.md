# Chapter 24. Designing identity and authorisation boundaries

**Manuscript draft · Proposed design and exercise**

Maya pastes a link into the wrong team channel. A reader in another tenant now knows the identifier of her request. If the server can fetch that row by ID alone, does anything stop a detail or a status message from leaking?

## The design

Tenant isolation starts with the authenticated context. A public identifier is a reference, not a secret and not an authority token. Scope the query by tenant and resource permissions. Build the returned projection from fields the caller may read. A model or agent should receive an even smaller view if it only needs a status explanation.

Resource authorisation can be built into a filtered query or performed by an explicit policy. Where the route should hide the existence of sensitive records, decide how unauthorised and absent resources share the same outward result. Internal telemetry can distinguish failures without copying ticket contents.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Reader
    participant B as Authenticated adapter
    participant C as Request query
    participant D as Database
    A->>B: GET request R42
    B->>C: Query R42 in verified tenant
    C->>D: Read permitted projection scoped to tenant and caller
    D-->>C: Matching row or no visible row
    alt Visible
    C-->>A: 200 with permitted fields
    else Hidden or absent
    C-->>A: 404
    end
```

*Figure 24.1. The server derives scope before querying. The result is an explicitly permitted projection.*

## Walk through the steps

1. **Establish the partition.** Resolve a verified tenant for the caller. Ignore tenant identifiers supplied by arbitrary request headers or body fields unless a trusted authentication design has explicitly established and checked them.

2. **Apply the boundary to the read.** Filter by tenant and request ID. Require ownership or reviewer permission. Keep the policy at the point where the relevant fields are available and ensure every alternate read path applies it.

3. **Project the result.** An employee can see their own request status. An agent explaining the status can receive a reason and an allowed next action. Keep private notes out of the tool projection.

4. **Choose the response.** Use the same documented 404 for hidden and missing resources. Review caches, metrics and related list endpoints for independent leaks. An administrator audit can use an appropriately privileged internal path.

5. **Repeat after a role change.** Remove the reader's access. A new request should reevaluate the rule before returning a cached or remembered result.

### Review every projection

The employee history can show submitted text and the status of the employee's own requests. A reviewer queue might need only the proposed service and duration until the reviewer opens one case. An assistant checking progress needs neither private notes nor credential details. Give these three operations their own deliberately small projections. Avoid returning a comprehensive request object and asking each client to filter it. The sensitive fields would already have left the application. When a new projection is added, run the same tenant and resource tests against its route.

## Exercise and expected evidence

Seed two tenants with intentionally similar request labels. Run owner read, different employee read, wrong tenant read, missing ID and revoked access. Assert response bodies, not only status codes. Check that no response includes the other tenant's requester name, status or ticket text.

## Trade-offs and limits

A scoped application query is straightforward and still depends on developers using the right read path. Database policies can add a second boundary once the connection and tenant-setting semantics are proven. Test pooled connections explicitly before relying on database session state. Cross-tenant administration deserves its own policy and audit path.

## Carry the decision forward

Chapter 7 applies the same care to a write with stronger consequences.

[Book contents](../CONTENTS.md) · [Previous · 23. Governing agent identity, capabilities and human approval](23-governing-agent-identity-capabilities-and-human-approval.md) · [Next · 25. Understanding selective disclosure with SD-JWT](25-understanding-selective-disclosure-with-sd-jwt.md)
