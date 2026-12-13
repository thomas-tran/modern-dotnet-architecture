# Chapter 2. Run ServiceMind on a laptop

**Manuscript draft · Existing Windows x64 lab**

Maya's ticket is still on the screen. Before adding a database or a model, find out which part of the application decides whether the assistant can run the eligibility query. This lab gives you the same request and three caller identities. The two denials happen at different points in the pipeline.

## The design

An entry adapter translates input from outside the application. In this lab the Minimal API accepts a synthetic actor and ticket. It checks the payload, sets one caller in the request scope and sends a typed query. The actor selector represents a trusted adapter in the exercise. A deployed adapter would supply caller identity from authentication.

Sinew's generator finds handlers at build time. The application registers the generated module. At dispatch time the route associates the query with its handler and its declared access requirements. The duration rule runs only after access succeeds. Review [the endpoint](../../src/ServiceMind.Eligibility/Program.cs) alongside [the query and handler](../../src/ServiceMind.Eligibility/Features/CheckEligibility.cs).

## Follow the request

```mermaid
sequenceDiagram
    participant A as Browser
    participant B as Minimal API
    participant C as Sinew dispatcher
    participant D as Duration policy
    A->>B: POST actor and ticket
    B->>C: Set caller and dispatch CheckEligibility
    alt Agent caller
    C-->>B: Denied by caller kind
    else Employee caller
    C-->>B: Denied by reviewer policy
    else Manager caller
    C->>D: Evaluate catalogue line
    D-->>C: Advisory eligibility result
    C-->>B: Successful query result
    end
    B-->>A: HTTP status and decision
```

*Figure 2.1. The agent is denied by caller kind, the employee by policy, and the manager reaches the same duration rule.*

## Walk through the steps

1. **Start the lab.** From the repository root with the .NET 10 SDK, run `dotnet run --project src/ServiceMind.Eligibility`. Open <http://127.0.0.1:5080>. You should see the actor selector and a prefilled seven-day request.

2. **Try the assistant.** Submit the prefilled ticket as the assistant acting for a manager. Expect HTTP 403 with `caller-kind-not-allowed`. The caller is still an agent because `ActingFor` does not convert the caller kind.

3. **Try the employee.** Submit the same text as the employee. Expect HTTP 403 with `policy-denied`. A user reaches the reviewer policy, which checks the synthetic user ID.

4. **Try the manager.** Submit the same text as the manager. Expect HTTP 200 and `eligible`. Change seven days to eight and expect `outside-policy`. The query succeeded in both cases. Its business answer changed.

5. **Try text outside the fixture.** Append a claim of approval to the original ticket. Expect `manual-review`. The lab uses a narrow text pattern and records no approval. Stop it with Ctrl+C when finished.

### Read the response like a developer

The difference is visible on the wire. The first two requests carry the same ticket. The third carries the same actor as the successful manager request but changes the duration.

| Observed response | Decision point | What to inspect next |
| --- | --- | --- |
| HTTP 403, `caller-kind-not-allowed` | Declared caller kinds | The access declaration on `CheckEligibility` |
| HTTP 403, `policy-denied` | Named reviewer policy | The synthetic reviewer in `LabPolicies` |
| HTTP 200, `outside-policy` | The duration rule | The catalogue limit in `RequestPolicy` |

When debugging, reproduce the same inputs before changing a rule. A response from the handler and a response from the dispatcher come from different responsibilities. If you change the duration to fix a caller denial, the handler will still never receive the query.

## Exercise and expected evidence

Open the browser network panel and compare the bodies from the two HTTP 403 responses. Then compare those denials with the manager's HTTP 200 and ineligible result. You should be able to point to the decision layer from the response alone.

The [lab verification record](../../guide/01-onboarding-eligibility.md) describes the ten HTTP checks for the published Windows x64 builds. They exercise the running executables and compare their decision bodies.

## Trade-offs and limits

The deliberate limitation is the synthetic identity adapter. Keep the app on loopback and use sample tickets. The fixture teaches how the policy behaves on known input. Measuring how well a model understands new wording is a separate experiment in Part IV.

## Carry the decision forward

Now that we can name the decision points, Chapter 3 assigns each of them an owner.

[Previous chapter](01-the-ticket-that-claimed-approval.md) · [Book contents](../CONTENTS.md) · [Next chapter](03-business-capability-ownership.md)
