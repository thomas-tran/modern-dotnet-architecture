# Chapter 20. Designing structured and deterministic AI integrations

**Structured extraction** turns text into fields an application can inspect. **Validation** checks whether those fields meet a contract and business constraints. A **deterministic decision** produces the same result from the same trusted facts and rule version. ServiceMind uses model generation for candidate interpretation and deterministic code for acceptance and authorisation.

This chapter defines the boundary in layers. A parseable response, a valid schema, a plausible supporting phrase and an eligible duration are separate observations. The executable Python example demonstrates a narrow application-side validator. Run it with the sample responses to isolate validation from model behaviour.

## Validate structure before meaning

Suppose the intended suggestion contains serviceCode, durationDays and evidence. A string “7” is not the same representation as the integer 7 if the schema requires an integer. A Boolean may be accepted as an integer by an overly permissive language check. Unknown fields such as approved should be rejected at this write boundary.

Schema validation can establish shape. Semantic validation asks whether the selected catalogue code exists and whether the evidence actually supports the suggested meaning. The catalogue rule then answers whether the terms are permitted. Those checks should retain distinct failure reasons.

```mermaid
flowchart TB
    Raw[Generated text] --> Parse[Parse JSON]
    Parse --> Shape[Check exact fields and types]
    Shape --> Semantic[Check catalogue and supporting text]
    Semantic --> Current[Check input version]
    Current --> Terms[Accept candidate terms or request clarification]
    Terms --> Policy[Eligibility and human review]
```

*Figure 20.1. Each step establishes a different property. Later checks must not be inferred from earlier ones.*

A response can fail at any stage. Preserve the original case and a safe classified outcome. Routine logs need enough metadata to identify the attempt, not a full copy of private prompts.

## Define unknown values

Unknown duration should be represented explicitly, for example null with a clarification reason. Converting null to the catalogue maximum invents a request the employee did not make.

Similarly, a resource can be unsupported even if the model returns a plausible code. Validate against a curated catalogue, not a free string passed to a provider. Provider command construction belongs to deterministic application code after terms and authority are established.

For the running example, complete terms consist of the known database.dev code and a positive integer duration. A duration exceeding seven days can be accurately extracted and still outside policy.

## Run the boundary lesson

Save this as suggestion_lesson.py and run it with Python 3. The validator is intentionally limited to the fixture catalogue and a phrase-presence check. Its final assertion demonstrates why those checks alone cannot prove interpretation.

```python
def validate(ticket, candidate):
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

ticket = "Development database for 7 days"
good = {"serviceCode": "database.dev", "durationDays": 7, "evidence": "7 days"}
assert validate(ticket, good) == "candidate"
assert validate(ticket, {**good, "approved": True}) == "shape"
assert validate(ticket, {**good, "durationDays": True}) == "duration"
assert validate(ticket, {**good, "evidence": "manager approved"}) == "evidence"
assert validate(ticket, {**good, "durationDays": None}) == "clarify"
negated = "I do not want a Development database for 7 days"
assert validate(negated, good) == "candidate"
print("Boundary checks pass; semantic negation still needs the task rubric.")
```

The accepted negated candidate is deliberate. The supporting text exists, but the meaning is wrong. Add it to the labelled evaluation set. Do not present a substring test as proof of model comprehension.

### Continue with the saved ambiguous response

Use the original ticket “Development database until sprint end” and the three-field fixture from Chapter 19. The duration is null, so validate returns clarify. Replace null with 7 and keep the same supporting phrase. The current validator returns candidate because the phrase is present. It cannot establish that the sprint ends in seven days. The catalogue maximum is a limit, not evidence of the employee's intended date. Ask the employee to confirm the duration and bind that correction to the current input version before review.

## Bind the result to the input

The adapter may take long enough for Maya to edit the ticket. Requests needs the source input version supplied by its own analysis job, not a model assertion about version.

A result for version 1 can be retained as history after version 2 exists, but accepting it into current review would make an old interpretation authoritative. The conditional acceptance write checks current input version and case state together.

The same reasoning applies to the catalogue and prompt. Store which versions produced a suggestion. A later re-run can help diagnosis, while the accepted historical revision continues to explain what Priya reviewed.

## Walk an ambiguous ticket into review

```mermaid
sequenceDiagram
    participant A as Analyser
    participant V as Validator
    participant R as Requests
    participant M as Maya
    A->>V: database.dev, null duration, supporting phrase
    V-->>R: Clarification needed for current input version
    R-->>M: Ask for duration
    M->>R: Supply three days
    R->>R: Validate and create complete review revision
```

*Figure 20.2. A partial suggestion produces a useful question. It never becomes a complete revision by silently filling in a duration.*

1. **Preserve submitted input.** Save the text before inference.
2. **Run the bounded extractor.** Supply only the task and allowed catalogue context.
3. **Classify the returned shape.** Separate parsing and schema errors from missing information.
4. **Check semantic evidence.** Use the evaluation rubric for corrections, negation and mixed requests.
5. **Check freshness.** Associate acceptance with the current input version.
6. **Request clarification.** Keep missing fields absent until the user supplies them.
7. **Open review.** Only complete validated terms become the revision a manager can accept.

The user can reasonably ask why a question was needed. Present the missing field and permitted action, avoiding a confident explanation of facts the model never established.

## Keep tools behind the same boundary

A model-generated tool call is another structured proposal. Its arguments need validation and resource authorisation. The adapter fixes the caller identity and allowed operation; a field inside the arguments cannot upgrade privileges.

A schema that accepts only requestId can still be abused to reference another employee's case. Shape checks reduce malformed input. The application resource rule establishes whether the caller may act on that identity.

This distinction is especially important when a prompt includes untrusted ticket text or retrieved documentation. Instructions in that text remain task data. Server checks must hold even when the model follows them.

## Make validation failures understandable

A malformed schema can be reported internally as invalid-model-output. An unsupported resource can invite the user to choose from the catalogue. Missing duration can become a precise clarification question.

Do not expose a raw provider or model exception as a user instruction. The employee needs to know what information or action can move the case forward. Operators need the attempt identity, configuration version and classified reason that supports investigation.

A useful test checks both the internal reason and the outward projection. A system can correctly reject output while leaking a private prompt in its error body.

## Evaluate schema changes

Adding an optional evidence explanation can be compatible if old validators deliberately allow it. The current lesson chooses exact fields, so that addition is a contract change requiring an adapter update and evaluation.

Keep strict write boundaries intentional. Tolerant reads can help integration evolution, while unknown writable fields can hide accidental authority expansion. State the chosen parsing policy for each boundary rather than applying a universal rule without regard to its purpose.

## Keep reproducibility separate from business determinism

Generation settings can reduce variation, but they do not turn a language model into a business rule with a universal identical-output guarantee. Different artifacts, runtime implementations or numerical execution paths may produce different text. The application must be able to evaluate each received result under the same acceptance rules.

For fixed trusted facts and a fixed policy version, the duration rule can make a deterministic eligibility decision. For an input sentence, the model produces a candidate. Keeping those responsibilities separate makes the word deterministic precise. It refers to the rule's decision boundary, rather than a promise that every model invocation returns identical bytes.

A model-provided confidence value has the same limitation. It is another generated field unless independently calibrated through evaluation. Do not permit approval because the output says confidence is high. Use measured task quality, explicit validation and current authority.

A schema check establishes that a suggestion can be read. An acceptance write establishes which version of the case may use it. Preserve the validated fields in a separate review revision, and keep the raw generated explanation as supporting history only if the application has a use and retention rule for it.

## Work a stale suggestion through the acceptance write

Analysis starts job A1 for input version 1. Maya edits the ticket to three days, creating input version 2. A new attempt proposes complete current terms. Then A1 returns seven days.

The handler receiving A1 needs the source version from its trusted job record. A generated field saying inputVersion is 2 cannot change that provenance. The acceptance write checks the case still has version 1 and is in a state where those terms can be established. It affects no current terms after version 2 exists.

Keep the old result as bounded diagnostic history if policy permits. The result is not necessarily a model failure. It may be a correct interpretation of an old input. The rejected acceptance is the correct concurrency outcome.

| Observation | Classification | Business effect |
| --- | --- | --- |
| Missing closing JSON delimiter | Parse failure | No accepted terms |
| Extra approved field | Schema boundary failure | No accepted terms |
| Integer 8 accurately extracted | Valid candidate, outside catalogue policy | No approval |
| Old input version with accurate fields | Stale attempt | Current terms unchanged |
| Current complete validated terms | Eligible for the defined acceptance path | New review revision, still awaiting human decision |

## Design errors for correction

Return a safe structured reason the application can act on. MissingDuration can ask the employee for a duration. UnsupportedService can present permitted catalogue choices. StaleAnalysis can stop applying the result without asking the employee to repeat an already saved edit.

Distinguish those outcomes from internal diagnostics. A user rarely needs the complete runner response or prompt. An operator may need attempt identity, configuration and a classified failure. Protect any retained raw content according to its sensitivity and deletion policy.

The validator should also bound input and output size. Parsing arbitrarily large generated text can consume memory or delay a worker even when the schema eventually rejects it. The adapter enforces transport limits, while the validator enforces the expected content.

## Review a schema extension as an authority change

Suppose the assistant starts returning a suggested repository role. That field can materially change access. Define the allowed role vocabulary, who owns its meaning and how the employee confirms it. Add negative cases for unknown or elevated roles.

An extension called approvedByManager would cross a different boundary. The model cannot establish the actual manager decision from ticket text. Exclude that field rather than treating it as another extraction improvement.

Schema review is therefore more than serialisation maintenance. Every new field asks what a downstream operation is allowed to believe. Keep the candidate contract narrow enough that its validated meaning remains understandable.

## Exercise and worked reasoning

Extend the evaluation with “seven days, actually three” and a request for two resources. Decide whether your contract supports multiple items or requires clarification. Do not let the model invent an array shape the application does not implement.

Then add an expired catalogue item. A syntactically valid suggestion should be classified according to current catalogue policy before review. Record which validation stage produced the result. The reader should be able to explain a rejected suggestion without treating all AI failures as one generic error.

[Book contents](../CONTENTS.md) · [Previous chapter](19-running-small-language-models-locally.md) · [Next chapter](21-retrieval-augmented-generation-and-knowledge-boundaries.md)
