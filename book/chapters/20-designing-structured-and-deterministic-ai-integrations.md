# Chapter 20. Designing structured and deterministic AI integrations

Chapter 19’s saved example leaves the duration empty to illustrate how to handle “until sprint end.” A live model may give a different answer. Save it and apply the same checks. Alex needs to know what those checks establish before ServiceMind can use either answer to update Maya’s database request.

**Structured extraction** turns text into fields. **Validation** checks those fields against a contract and the application's rules. A **deterministic decision** gives the same answer from the same trusted facts and policy version. A language model can propose a candidate while deterministic application code decides how that candidate may proceed.

We will read the response saved in Chapter 19, expose a deliberate limitation in a small validator and follow Maya's correction into a reviewable revision.

## Give every check a specific job

A JSON parser can establish that text has a readable structure. A schema can require a duration field to contain an integer or null. The catalogue can establish whether a proposed resource exists and whether a duration fits policy. None of those checks alone proves that the fields mean what the employee asked.

```mermaid
flowchart TB
    accTitle: Figure 20.1
    accDescr: Validation parses a bounded, unambiguous object, checks fields and types, looks up the service and examines supporting evidence. When the employee confirms complete terms, Requests guards their input version before making them reviewable. Approval is a separate human decision.
    Bytes[Bounded generated text] --> Parse[Parse one unambiguous JSON object]
    Parse --> Shape[Check exact fields and types]
    Shape --> Catalogue[Check known service]
    Catalogue --> Evidence[Assess support and missing facts]
    Evidence --> Confirm[Employee confirms complete terms]
    Confirm --> Current[Guard current input version]
    Current --> Review[Create reviewable terms]
    Review --> Human[Separate human approval]
    class Confirm,Human person
```

*Figure 20.1. Checks accumulate evidence for a particular purpose. A later decision must not assume a property that no earlier stage established.*

Treat duplicate JSON members as ambiguous input at this boundary. If one component reads the first duration and another reads the last, both can claim to have parsed the same text while using different terms. Choose a parsing policy and test it.

Use exact fields for this candidate write contract. An extra `approved` field asks the receiver to interpret authority that the model cannot establish. Reject it. This policy differs from the tolerant old-reader example in Chapter 12 because the purposes of those boundaries differ.

Null duration represents missing information. Replacing it with the catalogue maximum invents a request. Unknown resource codes require a catalogue choice or clarification, rather than being passed to a provider as free text.

**Alternatives.** Microsoft.Extensions.AI offers `GetResponseAsync<T>` on `IChatClient`. It derives a JSON schema from a C# type, requests that format and returns a `ChatResponse<T>` whose `TryGetResult` deserialises the reply. Its documentation warns that models are not guaranteed to honour the requested schema. Unless you pass your own `JsonSerializerOptions`, it deserialises with `AIJsonUtilities.DefaultOptions`, which keeps the lenient System.Text.Json defaults: an extra `approved` member is skipped and a repeated `durationDays` keeps its last value. `JsonSerializerOptions.Strict`, added in .NET 10, rejects both. The typed method can replace hand-written schema and decoding code. It cannot replace the catalogue, evidence and freshness checks, which still decide whether a typed value may proceed. [Typed chat responses and TryGetResult](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai.chatresponse-1) · [Strict JSON options in .NET 10](https://learn.microsoft.com/dotnet/core/whats-new/dotnet-10/libraries#strict-json-serialization-options)

## Run the saved candidate through a validator

Use `src/ServiceMind.Lessons/CandidateLesson.cs` in the .NET 10 companion. It tests a small fixture catalogue and a phrase-presence rule. The deliberate counterexamples show why that rule is insufficient for semantic acceptance.

### Give an untrusted object a narrow entrance

Start with the saved response from Chapter 19. After parsing and rejecting duplicate member names, the validator checks the exact set of fields and the catalogue code. Try adding an approved field. The set comparison rejects that entire shape before the model can supply a writable approval value.

```csharp
        if (candidate.ValueKind != JsonValueKind.Object) return "shape";
        var fields = candidate.EnumerateObject().Select(p =>
            p.Name).ToHashSet(StringComparer.Ordinal);
        if (!fields.SetEquals(["serviceCode", "durationDays", "evidence"])) return "shape";
        var service = candidate.GetProperty("serviceCode");
        if (service.ValueKind != JsonValueKind.String || service.GetString() != "database.dev")
            return "catalogue";
```

### What does the supporting phrase prove?

Read these last checks with Maya’s words “until sprint end” in front of you. The allowed duration is either a positive integer or null. The phrase must occur in the ticket. Ask whether either check connects the *meaning* of that phrase to a particular number of days.

```csharp
        var days = candidate.GetProperty("durationDays");
        if (days.ValueKind != JsonValueKind.Null &&
            (days.ValueKind != JsonValueKind.Number || !days.TryGetInt32(out var number) || number < 1))
            return "duration";
        var evidence = candidate.GetProperty("evidence");
        if (evidence.ValueKind != JsonValueKind.String ||
            string.IsNullOrEmpty(evidence.GetString()) ||
            !ticket.Contains(evidence.GetString()!, StringComparison.Ordinal))
            return "evidence";
        return days.ValueKind == JsonValueKind.Null ? "clarify" : "candidate";
```

### Change one value and keep the evidence

The fixture first represents the duration as unknown, then sets it to seven while keeping the same ticket and evidence. Predict the second verdict. These assertions deliberately capture the limit of the validator. A human correction or clarification still supplies the missing terms.

```csharp
        const string ambiguous = "Development database until sprint end";
        var fixture = new JsonObject
        {
            ["serviceCode"] = "database.dev", ["durationDays"] = null,
                ["evidence"] = "until sprint end"
        };
        Check.That(Test(fixture, ambiguous) == "clarify", "Expected clarification.");
        fixture["durationDays"] = 7;
        Check.That(Test(fixture, ambiguous) == "candidate",
            "Counterexample no longer demonstrates invented days.");
```

Run from the companion repository root with the saved candidate from Chapter 19.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- candidate artifacts/reader-labs/ai/candidate.json
```

With the authored null-duration fixture from Chapter 19, expect the standard checks to pass and the last line to say `Saved sprint-end candidate: clarify`. Without an argument, the command runs only its built-in cases. If using a live model result, keep its actual result and inspect the classification.

1. **Start with the saved bytes.** The parser walks nested objects and rejects repeated member names. Two duration fields carrying different values would otherwise make the answer depend on which field a parser retained.
2. **Compare two outcomes.** Run the authored fixture and inspect the final clarification line. In a separate copy change only the duration to seven. Supply the copy’s path and observe the candidate verdict. The ticket has supplied no new evidence for seven.
3. **Keep the original for review.** Compare each verdict with the original phrase and record the invented duration as an interpretation error. The [complete validator](../../src/ServiceMind.Lessons/CandidateLesson.cs) also checks extra fields, Boolean durations and negation.

File.ReadAllText accepts the UTF-8 file emitted by the PowerShell exercise, including a byte-order mark if present. Production adapters also need bounded byte counts, timeouts and classified parse errors. The lesson does not attempt a complete general-purpose JSON-schema implementation.

### Inspect the two candidates that still pass

The negated ticket includes “Development database for 7 days”, so the substring check passes even though the employee says they do not want it. The invented seven-day response for “until sprint end” also passes. The phrase occurs, but it does not support that number.

Those assertions expose the validator's limit. A returned `candidate` means the fixture checks passed. It is not a verified interpretation or permission to allocate. Retain those cases in the rubric and require a confirmation path appropriate to the task.

Do not repair negation by adding an untested universal word filter and calling it understanding. Test the actual supported vocabulary and expose uncertainty to the employee. An explicit catalogue form remains a useful fallback.

## Preserve the employee's correction

Stay in the alternative intake history introduced in Chapter 18. The assistant asks how long the database is needed and Maya supplies three days. These would be the first complete terms in that branch, not revision 2 of the main seven-day-to-three-day history. The application has a new source fact provided by the requester.

```mermaid
sequenceDiagram
    accTitle: Figure 20.2
    accDescr: Analysis proposes an unknown duration from version 1. Maya confirms three days and Requests saves input version 2. A later seven-day answer still belongs to version 1 and fails the acceptance guard. The current confirmed terms become a review revision.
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

## Run, expect, break

**Run.** From the repository root, run the validator from "Run the saved candidate through a validator" on the fixture saved in Chapter 19.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- candidate artifacts/reader-labs/ai/candidate.json
```

**Expect.** The command ends with `Saved sprint-end candidate: clarify`, after `Boundary checks pass; semantic negation still needs the task rubric.`

**Break.** Give the saved object two duration members instead of one: `{"serviceCode":"database.dev","durationDays":null,"durationDays":7,"evidence":"until sprint end"}`. Run the same command. It prints the boundary-check line, then `InvalidDataException: Duplicate JSON member.` and exits with code 1. The parser rejects the ambiguous object before any field check, so no later component can choose between the unknown duration and seven days.

Now consider Maya asking “What is the maximum duration Inventory permits?” That is a different question from how long she needs the database. The catalogue can answer the limit, and narrative documentation may explain why it exists. Chapter 21 obtains permitted source material without letting the explanation rewrite the accepted terms.

[Book contents](../CONTENTS.md) · [Previous chapter](19-running-small-language-models-locally.md) · [Next chapter](21-retrieval-augmented-generation-and-knowledge-boundaries.md)
