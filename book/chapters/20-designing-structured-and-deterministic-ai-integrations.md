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

Use `src/ServiceMind.Lessons/CandidateLesson.cs` in the .NET 10 companion. It tests a small fixture catalogue and a phrase-presence rule. The deliberate counterexamples show why that rule is insufficient for semantic acceptance.

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class CandidateLesson
{
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        RejectDuplicates(document.RootElement);
        return document.RootElement.Clone();
    }

    private static void RejectDuplicates(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException("Duplicate JSON member.");
                RejectDuplicates(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) RejectDuplicates(item);
    }

    public static string Validate(string ticket, JsonElement candidate)
    {
        if (candidate.ValueKind != JsonValueKind.Object) return "shape";
        var fields = candidate.EnumerateObject().Select(p =>
            p.Name).ToHashSet(StringComparer.Ordinal);
        if (!fields.SetEquals(["serviceCode", "durationDays", "evidence"])) return "shape";
        var service = candidate.GetProperty("serviceCode");
        if (service.ValueKind != JsonValueKind.String || service.GetString() != "database.dev")
            return "catalogue";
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
    }

    public static void Run(string? savedPath = null)
    {
        const string ticket = "Development database for 7 days";
        var good = new JsonObject
        {
            ["serviceCode"] = "database.dev", ["durationDays"] = 7, ["evidence"] = "7 days"
        };
        string Test(JsonNode value, string text = ticket) =>
            Validate(text, Parse(value.ToJsonString()));
        Check.That(Test(good) == "candidate", "Expected candidate.");
        var changed = (JsonObject)good.DeepClone();
        changed["approved"] = true;
        Check.That(Test(changed) == "shape", "Unknown writable field accepted.");
        changed = (JsonObject)good.DeepClone();
        changed["durationDays"] = true;
        Check.That(Test(changed) == "duration", "Boolean duration accepted.");
        changed["durationDays"] = 0;
        Check.That(Test(changed) == "duration", "Non-positive duration accepted.");
        changed["durationDays"] = null;
        Check.That(Test(changed) == "clarify", "Missing duration was invented.");
        changed = (JsonObject)good.DeepClone();
        changed["evidence"] = "manager approved";
        Check.That(Test(changed) == "evidence", "Absent evidence accepted.");
        changed = (JsonObject)good.DeepClone();
        changed["serviceCode"] = "unknown";
        Check.That(Test(changed) == "catalogue", "Unknown catalogue code accepted.");
        Check.That(Test(new JsonArray("database.dev", 7)) == "shape", "Array accepted.");
        Check.That(Test(good, "I do not want a Development database for 7 days") == "candidate",
            "The counterexample must expose the substring rule's limit.");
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
        Check.Throws<InvalidDataException>(() => Parse("""{"durationDays":3,"durationDays":7}"""));
        Console.WriteLine("Boundary checks pass; semantic negation still needs the task rubric.");
        if (savedPath is not null)
            Console.WriteLine("Saved sprint-end candidate: " +
                Validate(ambiguous, Parse(File.ReadAllText(savedPath))));
    }
}
```

Run from the companion repository root with the saved candidate from Chapter 19.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- candidate artifacts/reader-labs/ai/candidate.json
```

With the authored null-duration fixture from Chapter 19, expect the standard checks to pass and the last line to say `Saved sprint-end candidate: clarify`. Without an argument, the command runs only its built-in cases. If using a live model result, keep its actual result and inspect the classification.

Read the implementation in stages.

1. **Check the object.** A list of plausible values is not the declared object contract.
2. **Check exact field membership.** Reject unknown writable fields and missing required ones.
3. **Check catalogue identity.** This fixture supports database.dev only.
4. **Check duration representation.** An integer must be positive. The JSON kind must be Number, and TryGetInt32 must succeed; a Boolean, string, fractional number or out-of-range value is not an accepted integer.
5. **Check the supporting phrase.** It must be a non-empty string found in the original ticket.
6. **Classify missing information.** Null asks for clarification. Other passing objects are still only candidates.
7. **Parse saved JSON under the declared policy.** Parse walks object properties with a set of names and rejects duplicates before validation. JsonElement.Clone keeps the parsed value available after its JsonDocument is disposed.

File.ReadAllText accepts the UTF-8 file emitted by the PowerShell exercise, including a byte-order mark if present. Production adapters also need bounded byte counts, timeouts and classified parse errors. The lesson does not attempt a complete general-purpose JSON-schema implementation.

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
