# Chapter 20. Designing structured and deterministic AI integrations

Continue with Chapter 19's authored null-duration fixture. A live runner may return a different object; preserve it and apply the same checks. Before either result can affect R42, Alex needs to explain what validation actually establishes.

**Structured extraction** turns text into fields. **Validation** checks those fields against a contract and the application's rules. A **deterministic decision** gives the same answer from the same trusted facts and policy version. A language model can propose a candidate while deterministic application code decides how that candidate may proceed.

We will read the response saved in Chapter 19, expose a deliberate limitation in a small validator and follow Maya's correction into a reviewable revision.

## Give every check a specific job

A JSON parser can establish that text has a readable structure. A schema can require a duration field to contain an integer or null. The catalogue can establish whether a proposed resource exists and whether a duration fits policy. None of those checks alone proves that the fields mean what the employee asked.

```mermaid
flowchart TB
    Bytes[Bounded generated text] --> Parse[Parse one unambiguous JSON object]
    Parse --> Shape[Check exact fields and types]
    Shape --> Catalogue[Check known service]
    Catalogue --> Evidence[Assess support and missing facts]
    Evidence --> Confirm[Employee confirms complete terms]
    Confirm --> Current[Guard current input version]
    Current --> Review[Create reviewable terms]
    Review --> Human[Separate human approval]
```

*Figure 20.1. Checks accumulate evidence for a particular purpose. A later decision must not assume a property that no earlier stage established.*

Treat duplicate JSON members as ambiguous input at this boundary. If one component reads the first duration and another reads the last, both can claim to have parsed the same text while using different terms. Choose a parsing policy and test it.

Use exact fields for this candidate write contract. An extra `approved` field asks the receiver to interpret authority that the model cannot establish. Reject it. This policy differs from the tolerant old-reader example in Chapter 12 because the purposes of those boundaries differ.

Null duration represents missing information. Replacing it with the catalogue maximum invents a request. Unknown resource codes require a catalogue choice or clarification, rather than being passed to a provider as free text.

## Run the saved candidate through a validator

Use Python 3 in the exercise directory from Chapter 19. Save this listing as `suggestion_lesson.py`. It tests a small fixture catalogue and a phrase-presence rule. The deliberate counterexamples show why that rule is insufficient for semantic acceptance.

```python
import json
from pathlib import Path
import sys

def validate(ticket, candidate):
    if type(candidate) is not dict:
        return "shape"
    if set(candidate) != {"serviceCode", "durationDays", "evidence"}:
        return "shape"
    if candidate["serviceCode"] != "database.dev":
        return "catalogue"
    days = candidate["durationDays"]
    if days is not None and (type(days) is not int or days < 1):
        return "duration"
    phrase = candidate["evidence"]
    if not isinstance(phrase, str) or not phrase or phrase not in ticket:
        return "evidence"
    return "clarify" if days is None else "candidate"

def unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("duplicate JSON member")
        result[key] = value
    return result

ticket = "Development database for 7 days"
good = {"serviceCode": "database.dev", "durationDays": 7, "evidence": "7 days"}
assert validate(ticket, good) == "candidate"
assert validate(ticket, {**good, "approved": True}) == "shape"
assert validate(ticket, {**good, "durationDays": True}) == "duration"
assert validate(ticket, {**good, "evidence": "manager approved"}) == "evidence"
assert validate(ticket, {**good, "durationDays": None}) == "clarify"
assert validate(ticket, ["database.dev", 7]) == "shape"
negated = "I do not want a Development database for 7 days"
assert validate(negated, good) == "candidate"
ambiguous = "Development database until sprint end"
fixture = {"serviceCode": "database.dev", "durationDays": None,
           "evidence": "until sprint end"}
assert validate(ambiguous, fixture) == "clarify"
assert validate(ambiguous, {**fixture, "durationDays": 7}) == "candidate"
try:
    json.loads('{"durationDays":3,"durationDays":7}', object_pairs_hook=unique_object)
except ValueError:
    pass
else:
    raise AssertionError("Duplicate fields must fail.")
print("Boundary checks pass; semantic negation still needs the task rubric.")
if len(sys.argv) == 2:
    candidate = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig"),
                           object_pairs_hook=unique_object)
    print("Saved sprint-end candidate:", validate(ambiguous, candidate))
```

Run with the saved candidate file.

```shell
python suggestion_lesson.py candidate.json
```

With the authored null-duration fixture from Chapter 19, expect the standard checks to pass and the last line to say `Saved sprint-end candidate: clarify`. Without an argument, the script runs only its built-in cases. If using a live model result, keep its actual result and inspect the classification.

Read the implementation in stages.

1. **Check the object.** A list of plausible values is not the declared object contract.
2. **Check exact field membership.** Reject unknown writable fields and missing required ones.
3. **Check catalogue identity.** This fixture supports database.dev only.
4. **Check duration representation.** An integer must be positive. A Boolean is deliberately excluded even though Python treats it as an integer subtype.
5. **Check the supporting phrase.** It must be a non-empty string found in the original ticket.
6. **Classify missing information.** Null asks for clarification. Other passing objects are still only candidates.
7. **Parse saved JSON under the declared policy.** The object-pairs hook rejects duplicate members before validation.

The file loader accepts the encoding emitted by the PowerShell exercise. Production adapters also need bounded byte counts, timeouts and classified parse errors. The lesson does not attempt a complete general-purpose JSON-schema implementation.

### Inspect the two candidates that still pass

The negated ticket includes “Development database for 7 days”, so the substring check passes even though the employee says they do not want it. The invented seven-day response for “until sprint end” also passes. The phrase occurs, but it does not support that number.

Those assertions expose the validator's limit. A returned `candidate` means the fixture checks passed. It is not a verified interpretation or permission to allocate. Retain those cases in the rubric and require a confirmation path appropriate to the task.

Do not repair negation by adding an untested universal word filter and calling it understanding. Test the actual supported vocabulary and expose uncertainty to the employee. An explicit catalogue form remains a useful fallback.

## Preserve the employee's correction

Stay in the alternative intake history introduced in Chapter 18. The assistant asks how long the database is needed and Maya supplies three days. These would be the first complete terms in that branch, not revision 2 of the main seven-day-to-three-day history. The application has a new source fact provided by the requester.

```mermaid
sequenceDiagram
    participant A as Analysis
    participant R as Requests
    participant M as Maya
    participant D as Requests database
    A-->>R: Candidate for input version 1, duration unknown
    R-->>M: Ask for requested duration
    M->>R: Confirm three days
    R->>D: Save current correction as input version 2
    A-->>R: Old attempt proposes seven days for version 1
    R->>D: Attempt acceptance only for source version 1
    D-->>R: Current input is 2, reject stale acceptance
    R->>D: Validate confirmed current terms and save review revision
```

*Figure 20.2. The correction changes the source input. An accurate or inaccurate result from the older attempt cannot replace it.*

The analysis job's source version comes from trusted application state. A generated field claiming version 2 cannot change the job that produced it. Guard acceptance against the current input version and permitted case state, using the conditional-write reasoning in Chapter 10.

A stale candidate can be a correct interpretation of an old ticket. Classify its rejection as a concurrency outcome, independently of model quality. Preserve bounded diagnostic history where useful, while leaving current terms unchanged.

A review revision identifies the complete terms presented for a decision. An input version identifies the source analysed. Those counters can diverge. A spelling edit can require fresh analysis without necessarily changing material terms.

## Turn classified failures into useful actions

The following table describes the complete acceptance path, including catalogue and freshness checks beyond the small validator.

| Observation | Internal classification | Employee-facing continuation |
| --- | --- | --- |
| Malformed JSON or duplicate member | Parse failure | Keep the request and offer explicit fields or another bounded attempt. |
| Extra approved field | Candidate contract violation | Reject the candidate without applying the authority field; preserve the request. |
| Unknown service | Unsupported catalogue item | Offer permitted catalogue choices. |
| Missing duration | Clarification required | Ask how many days are needed. |
| Accurate eight-day duration | Complete candidate outside policy | Explain the limit and ask for revised terms or the stated exception path. |
| Old source version | Stale analysis | Keep the employee's current correction without asking them to resubmit it. |

The user needs the next useful action. The operator needs an attempt identity, configuration and classified reason. Returning raw prompt or provider exceptions can confuse the employee and disclose unrelated material.

A model-generated confidence score is another proposed value unless evaluated and calibrated independently. It cannot make an unsupported date authoritative. Changing generation settings can affect repeatability, but the application still needs to classify every received result.

## Extend the contract deliberately

The wider onboarding request eventually adds repository roles and several tasks. A role is more consequential than another display label. Define its allowed vocabulary, owner and confirmation rule before adding it to the candidate schema.

For the first extension, use a versioned list of known task types with bounded size. Validate each task's parameters and reject duplicates or incompatible combinations under the plan policy. Chapter 22 works through that plan. The extractor cannot add arbitrary scripts or provider commands.

A model-selected tool call is also a structured proposal. Even perfect schema compliance cannot establish whether the actor may read the requested case. Tool identity and resource checks belong to the server and are developed in Chapter 23.

### Exercise the acceptance decision

Start with the saved null-duration candidate. Change the duration to 7. Predict the validator's result and explain why it is still insufficient. Then change the phrase to words absent from the ticket. The first is a semantic problem left open by the fixture. The second is a support check the fixture can reject.

Now consider Maya asking “What is the maximum duration Inventory permits?” That is a different question from how long she needs the database. The catalogue can answer the limit, and narrative documentation may explain why it exists. Chapter 21 obtains permitted source material without letting the explanation rewrite the accepted terms.

[Book contents](../CONTENTS.md) · [Previous chapter](19-running-small-language-models-locally.md) · [Next chapter](21-retrieval-augmented-generation-and-knowledge-boundaries.md)
