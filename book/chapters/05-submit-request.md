# Chapter 5. Submit a request as a vertical slice

**Manuscript draft · Proposed design and exercise**

Maya’s browser closes as she clicks Submit. She later opens ServiceMind and needs to find the request. Eligibility alone gave her an answer. Submission must create an identifiable record even when the response is lost.

## The design

A vertical slice groups an operation from HTTP through its business behaviour. For submission, the request and handler belong together with their validation and result contract. The endpoint owns HTTP details. The request handler owns creation. Work that belongs to analysis can follow later after the record exists.

Define a typed input with ticket text and derive the authenticated actor and tenant from the request context. The handler constructs a new pending record. Keep a clear distinction between the inbound model and the durable state. The public contract should not let a client set status or owner.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Employee
    participant B as Submit endpoint
    participant C as Sinew pipeline
    participant D as Requests database
    A->>B: POST ticket text
    B->>C: Dispatch SubmitRequest
    alt Caller or input rejected
    C-->>B: Denial or validation error
    B-->>A: HTTP problem
    else Accepted
    C->>D: Insert pending request and initial revision
    D-->>C: Request R42 committed
    C-->>B: Created result
    B-->>A: 201 and request URL
    end
```

*Figure 5.1. Validation and access precede the first durable write. The response follows the commit.*

## Walk through the steps

1. **Shape the route.** Accept a bounded text payload. Return a clear validation result for empty or oversized input. Derive tenant and requester from authentication, not the payload.

2. **Name the command.** Use `SubmitRequest` because the operation asks the owner to create state. Declare who may send it. A caller able to submit a ticket gains no ability to review another user's request.

3. **Create the initial record.** Assign a request ID and put the first revision in a pending state. Record the terms only when they have been accepted into the request domain. A raw ticket can exist before any catalogue terms are known.

4. **Commit before acknowledging creation.** After the transaction commits, return 201 with the new location. If the write fails, the request has no durable ID the user can rely on.

5. **Inspect the read path.** Use the returned location to read the same case as its owner. Scope the query by tenant and resource access. Chapter 11 introduces retry receipts for a lost response.

### Decide what the endpoint can promise

| Condition | HTTP result in the proposed contract | Durable state |
| --- | --- | --- |
| Authenticated employee supplies usable text | 201 with a location | A case exists and may await analysis |
| Empty or oversized text | 400 | No case is created |
| Commit fails | Server error | The client should check before assuming creation |
| Commit succeeds but the response is lost | Client sees a transport failure | The case can exist |

Use a unique database constraint for the request identifier. A new request may observe a connection failure even when the transaction committed and its acknowledgement was lost. The response contract describes what the API knows. A later idempotency receipt lets a client retry the intended operation rather than guessing from the transport error.

## Exercise and expected evidence

Propose requests with empty text, caller-supplied status and valid input. Verify the true results by querying the requests store, not simply by inspecting the status code. Run a fourth case where the database write fails and confirm no request is reported as created.

## Trade-offs and limits

The smallest implementation has one write handler and no general repository abstraction. A use case port becomes valuable when conditional writes and several domain rules need to be tested independently. A direct insert can still be tested against a database. A request ID identifies a case and by itself does not make a repeat safe.

## Carry the decision forward

Once the record exists, Chapter 6 makes sure its identifier cannot grant access.

[Previous chapter](04-modular-monolith.md) · [Book contents](../CONTENTS.md) · [Next chapter](06-tenant-safe-reads.md)
