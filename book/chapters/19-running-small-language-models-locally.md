# Chapter 19. Running small language models locally

Alex wants to see whether a small model can interpret Maya's ticket on a development machine. His first test is deliberately narrow. Can the model identify the catalogue item and number of days while leaving a missing duration unanswered?

A **local model runner** loads a model and serves inference on a machine the developer controls. A **model artifact** contains the trained weights and related configuration. **Quantisation** represents weights with reduced numerical precision to change storage and execution costs. **Context size** limits the input and generated content a run can handle.

These settings influence quality, memory and latency. Running locally removes the need for an initial cloud account, but it does not remove operational or licensing decisions. This chapter specifies a reproducible local experiment using Ollama as the proposed runner. The book has not selected or measured a final model.

## Understand what smaller means before selecting a model

A model's **parameters** are numerical values learned during training. Parameter count is one rough indication of model size, but it does not establish task quality or the memory needed for a particular run. The stored representation, input length and serving configuration also matter.

**Quantisation** represents some model values with fewer bits to reduce storage or computation requirements. It can change resource use and output quality. Two artifacts with the same model family name but different quantisation are different evaluation candidates. Record the actual artifact rather than only the advertised family.

The **context window** bounds the amount of material a model can consider in an invocation. Ticket text, instructions, examples and retrieved passages all consume context. A small extraction task can often use a tightly bounded input. Passing an entire knowledge base increases cost and can introduce unrelated material without improving the task.

These definitions explain the local-first choice. The reference task needs a short structured interpretation, not broad autonomous reasoning. Start with candidates that fit the reader's hardware and license requirements, then evaluate the task. No parameter count guarantees that a candidate handles corrections or negation correctly.

## Choose the task and candidate together

Use the structured extraction task from Chapter 18. Candidates such as a small Qwen family model can be evaluated, but select an exact artifact only after checking availability, licence, hardware and structured-output support. A mutable model tag alone is an incomplete experiment record.

Record runner version, artifact digest, quantisation, prompt, context limit and generation settings. Record CPU, memory, accelerator and operating system. A model that fits in memory may still be too slow for the desired interaction.

Keep a deterministic fixture available. It permits the browser lab and CI to test application boundaries without downloading a model. Live inference evaluation is a separate optional activity.

## Place inference behind an application adapter

```mermaid
flowchart LR
    Job[Analysis job and input version] --> Adapter[Local inference adapter]
    Adapter --> Runner[Ollama on loopback]
    Runner --> Output[Generated structured text]
    Output --> Validation[Schema and semantic checks]
    Validation --> Result[Suggestion or clarification]
```

*Figure 19.1. The adapter owns timeout and transport translation. The application validates output before it can become accepted terms.*

The adapter sends only the task input and permitted catalogue context. It should not supply broad service credentials or arbitrary internal documents. Locality is a deployment property: verify that the configured endpoint and runtime actually remain local when making that claim.

Use bounded concurrency. One web request per CPU core is not automatically a sensible inference policy. Model memory and runner scheduling can make too many concurrent calls slower and less predictable.

## Prepare the environment explicitly

A **token** in the model context is a unit of text used by the model, often a word fragment. A **structured response** is output shaped for application parsing. Here a **JSON schema** describes the permitted fields and value types. The client requests a single complete response by turning streaming off. The adapter will still decode and validate the generated text.

Install Ollama using its documented platform instructions, select a candidate compatible with the machine and obtain the model under its licence. Confirm the runner and installed model using the commands appropriate to that installation.

The following PowerShell example asks for the name of an already installed candidate. It does not select a model or download one. It sends a non-streaming request to the standard local generate endpoint. Review the current runner documentation when executing it. [Generate API](https://docs.ollama.com/api/generate)

```powershell
$model = Read-Host 'Installed model name to evaluate'
$body = @{
    model = $model
    prompt = 'Extract the requested duration. Ticket: Development database for 7 days. Return JSON with durationDays.'
    stream = $false
    format = @{
        type = 'object'
        properties = @{ durationDays = @{ type = 'integer' } }
        required = @('durationDays')
        additionalProperties = $false
    }
} | ConvertTo-Json -Depth 8
$reply = Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:11434/api/generate' -ContentType 'application/json' -Body $body
$reply.response
```

Expect a response field containing JSON for the selected schema if the candidate and runner support that request. A plausible value of 7 on this example is a connectivity and shape check. It establishes no held-out quality result.

### Keep one response for the next chapter

The one-field command above is a connectivity probe. The complete candidate contract also names a catalogue item and supporting text, and permits an unknown duration. For the synthetic ticket “Development database until sprint end”, keep the following authored response fixture. It makes no claim about a particular model's output.

```json
{"serviceCode":"database.dev","durationDays":null,"evidence":"until sprint end"}
```

When using a runner, request those fields and preserve the decoded candidate with its source ticket and input version. The saved fixture lets you continue without inference. Chapter 20 passes this object through the application validator and explains why a missing duration requires clarification.

## Understand structured output

A JSON schema describes permitted fields and types. Supplying it through the format option constrains the representation returned by supported runner/model combinations. A syntactically correct duration can still be semantically wrong.

For “seven days, actually three”, both numbers occur in the text. An exact-quote check cannot decide whether the model understood the correction. The held-out labels must cover that meaning.

A constrained schema also does not supply authorisation. Exclude approval fields and identity claims from the output contract. If the model produces an attempted tool instruction inside a text field, treat it as input data. [Structured outputs](https://docs.ollama.com/capabilities/structured-outputs)

## Walk a complete candidate evaluation

1. **Establish the runner.** Verify endpoint, version and installed artifact. Record the exact digest and settings.
2. **Run a connectivity case.** Use the seven-day example and inspect the raw response and decoded suggestion.
3. **Run held-out data.** Keep prompt, catalogue and scoring constant across candidates.
4. **Measure failures.** Count timeouts, invalid JSON, wrong values and inappropriate confident answers.
5. **Measure resources.** Separate model load time from warmed inference. Observe process and accelerator memory with the chosen tools.
6. **Compare with the baseline.** Use case quality and abstention as well as latency.
7. **Choose or defer.** A candidate earns adoption only against the declared quality and resource objectives.

Do not hide failed calls from latency reporting. If slow calls time out and are excluded, the remaining percentile can make an unsuitable configuration look fast.

## Design the unavailable-runner path

```mermaid
sequenceDiagram
    participant W as Analysis worker
    participant O as Ollama
    participant R as Requests
    W->>O: Bounded request for input version 3
    Note over W,O: Runner unavailable or timeout
    W->>W: Record attempt and classified failure
    W-->>R: Analysis pending or manual triage outcome
    Note over W,R: Original case and input remain durable
```

*Figure 19.2. Inference failure leaves a recoverable case. It does not supply invented terms or require the employee to re-enter the ticket.*

Retry policy depends on failure class. A temporary connection failure can be retried within a bounded policy. A permanently unsupported schema or missing model requires configuration correction. A valid but ambiguous suggestion requires clarification rather than repeated calls hoping for a favourable answer.

Tie each attempt to the input version. A result returning after an edit must not open review for the old text. The worker can preserve it for diagnosis and schedule current analysis according to policy.

## Report what the machine established

Separate first-use download, model loading, prompt processing, generation and application validation. Report the elapsed interval used for each figure. The runner can supply its own duration and token counters, while wall-clock application latency includes transport and waiting.

A laptop observation cannot establish cloud performance. Quantisation, hardware, power settings and concurrency can change the result. Publish configuration and representative errors so another developer can judge relevance.

## Keep the runner interface replaceable

The application-facing analysis contract should describe ticket interpretation, not Ollama-specific counters or HTTP fields. The adapter can translate runner output into a suggestion and retain safe diagnostic metadata separately.

This makes a second candidate runner an experiment rather than a domain rewrite. The replacement still needs the same schema, version binding, timeout classification and evaluation. An interface gives a place for substitution; equivalent behaviour comes from the tests.

Keep transport failures distinct from model-quality failures. An HTTP connection refusal, a syntactically invalid answer and a semantically wrong duration need different recovery. The first can indicate dependency availability, the second an output-contract problem, and the third a task-performance issue.

## Compare cold and warm inference

A first call can include loading weights and preparing runtime state. Subsequent calls may reuse that state. Report both when interactive experience or scale-to-zero behaviour matters.

Use the same declared input lengths and output limits across candidates. A longer explanation can consume more generation time without improving the fields the application uses. Limiting output to the task schema can make the comparison more relevant.

An accelerator's reported free memory is not the whole host budget. The web process, database tools and other workloads can influence the experiment. Record concurrent activity and avoid turning an observed laptop result into a hardware minimum for every contributor.

## Record enough detail to repeat the result

Write one record for each combination of runner, model and prompt. Include the model digest, runner version, prompt and schema versions, catalogue revision, generation settings and machine. A **digest** is a compact fingerprint of an artifact. It identifies the exact model files even when the display name stays the same.

Then record two trials using the same synthetic ticket. Start the first without the model loaded and report the first-response time. Run the second while the model is resident and report that result separately. If the second run changes the behaviour rather than just its timing, compare the captured settings and decoded output before combining the observations.

Finally record one invalid or ambiguous ticket. A candidate that processes a clear sentence quickly can still invent values in the case that matters for admission. Bring that case back to the evaluation in Chapter 18.

## Walk one response through the adapter

The HTTP response from the runner is an outer transport response. Within it, the generated response field contains text intended to satisfy the extraction schema. Parse the outer response first, check transport success, then validate the generated content through Chapter 20's boundary.

1. **Load the intended artifact.** Record its digest, runner version and generation settings.
2. **Send one bounded ticket.** Include a known catalogue and an explicit representation for missing duration.
3. **Inspect transport outcome.** Distinguish refusal, timeout, connection failure and successful response.
4. **Parse generated content.** JSON within a response string still needs its own parse and validation.
5. **Check the suggestion against the input.** A well-formed number can remain the wrong number.
6. **Retain the application attempt.** Associate the outcome with the job's trusted input version.

The connectivity command earlier in this chapter exercises the runner interface. It does not persist a case or establish model quality. Its expected result is evidence that the chosen runner and artifact can answer this request shape.

## Explain the local security boundary

Local inference keeps this invocation within the selected local environment. That is useful when the developer wants to experiment without a cloud model account. It does not automatically establish that every tool, telemetry path or document source stays local.

Identify the process that owns the listening port and which interfaces it binds. A runner exposed to another machine needs a deliberate network and access design. Prompts can contain sensitive tickets even when there is no production data in the book's synthetic exercise.

The model artifact also has provenance and usage terms. An openly downloadable model can have a license with conditions. Record the chosen license and permitted use in the eventual distribution plan. Avoid describing all small downloadable models as interchangeable open-source components.

## Make failure cost part of the comparison

A loaded model may answer quickly while its first invocation needs substantial loading work. A process restart during evaluation can therefore change the observed distribution. Separate artifact acquisition, runner startup, model loading and warmed requests.

When a call times out, record whether the runner may still be working. An application retry can overlap the first computation and increase overload. Limit outstanding inference work and choose a bounded retry policy. The durable case permits later analysis or manual triage without unbounded concurrent calls.

The final selection should combine task outcomes, resource requirements, startup behaviour and failure recovery. The book deliberately leaves the winner open until a reproducible candidate evaluation supplies that evidence.

> **Try it yourself**
>
> Send the same synthetic ticket twice, adding “actually three days” on the second request. Inspect the decoded duration and supporting phrase together. A schema-valid value of seven in the corrected ticket is a semantic error. Record the selected model and prompt version with that observation.

## Exercise and worked reasoning

Stop the local runner while the application fixture remains available. Which tests should still pass? Caller denial, duration policy and HTTP response mapping can still be verified through the deterministic lab. Live extraction should show a classified dependency failure.

Then change the candidate model without changing the prompt. Re-run the same held-out cases and compare corrections and abstentions. Treat any improvement as specific to that configuration and task. Chapter 20 strengthens the application validation around every candidate.

[Book contents](../CONTENTS.md) · [Previous chapter](18-where-artificial-intelligence-belongs-in-an-application.md) · [Next chapter](20-designing-structured-and-deterministic-ai-integrations.md)
