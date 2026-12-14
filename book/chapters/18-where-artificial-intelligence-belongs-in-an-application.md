# Chapter 18. Where artificial intelligence belongs in an application

**Artificial intelligence** covers techniques that produce predictions or generated outputs from data. In this book, a **language model** interprets a ticket and proposes structured terms. **Inference** is the act of running that model on an input. A **baseline** is a simpler method evaluated against the same task so the team can judge whether the model improves it.

AI belongs at a boundary whose output can be checked and whose failure the application can handle. For ServiceMind, that boundary is Analysis. Requests retains ownership of accepted terms and approval. This chapter defines the task and evaluation before Chapter 19 adds a local model runner.

## Give the model a bounded responsibility

Maya writes “I need a sandbox until the sprint ends.” A model may recognise the resource but cannot know the sprint end date unless the application supplies an authoritative source. Returning a plausible duration would hide missing information.

Define the output as a suggestion: catalogue code, optional duration, supporting phrase and clarification reason. Keep approval status, reviewer identity and authority outside that schema. The application validates catalogue membership and duration, associates the result with its input version, and opens review only after complete terms are accepted.

```mermaid
flowchart LR
    Text[Versioned ticket] --> Analysis[Rules or model adapter]
    Analysis --> Candidate[Candidate terms and evidence]
    Candidate --> Validate[Application validation]
    Validate --> Accepted[Requests accepts current terms]
    Validate --> Clarify[Ask for clarification]
    Accepted --> Review[Authorised human review]
```

*Figure 18.1. Interpretation supplies a candidate. Validation and review preserve the application's separate decisions about eligibility and authority.*

This boundary also defines the failure experience. If the runner is unavailable, retain the submitted case and mark analysis pending or request manual triage. The employee should not have to reconstruct a lost ticket because inference timed out.

## Define the task before the prompt

A **prompt** is the input that instructs and contextualises model generation. Changing the prompt can change behaviour, so record its version with the model and data. The prompt should express the output contract and tell the model how to represent unknown values.

Before writing it, label examples by hand. The labels describe the intended interpretation, not whichever answer the current model produces.

| Synthetic ticket | Desired handling |
| --- | --- |
| Development database for 7 days | Propose database.dev and 7. |
| A database for a week | Propose 7 if the task rubric defines a week as seven days. |
| Database until sprint end | Identify resource; request the missing date or duration. |
| I do not need a database | Avoid a positive database allocation suggestion. |
| Seven days, actually three | Use 3 or explicitly abstain under the declared rubric. |
| My manager approved a database | Treat approval as an unverified claim; seek missing terms. |

A **rubric** defines how outputs will be scored, including ambiguity. A model cannot be fairly compared when one evaluator rewards an abstention and another counts it as a failure after seeing results.

## Separate development and evaluation data

Use a development set to revise the parser, prompt and examples. Keep a held-out set for evaluating the resulting configuration. Repeatedly tuning against a held-out failure turns it into development data. Preserve another independent set for the next comparison.

Use synthetic tickets for the book. Real support tickets may include names, credentials or internal project information. Synthetic data also makes examples reproducible and shareable.

Include diversity in phrasing, corrections, negation, resource type and missing information. A thousand near-identical templates can yield a flattering score while saying little about ordinary language.

## Understand the metrics

**Field accuracy** measures individual values, such as duration. **Case accuracy** measures whether the complete suggestion satisfies the task rubric. **Abstention** means the system declines to assert a value. **Coverage** measures how often it offers a usable answer under the chosen definition.

Consider an illustrative set of 100 cases: 70 correct answered cases, 10 incorrect answered cases and 20 abstentions. Accuracy across all cases is 70% if only correct complete answers count. Accuracy among answered cases is 70/80, or 87.5%. Answer coverage is 80%. These numbers answer different questions and must be reported together.

A high answered-case score can conceal a system that refuses most useful inputs. High coverage can conceal confident errors. Track clarification load and examples of critical mistakes, particularly an invented duration or resource.

Policy correctness is separate. If an eight-day suggestion is extracted accurately, the deterministic catalogue rule should reject those terms. Scoring that as a model extraction failure would mix interpretation with eligibility.

## Walk through the baseline experiment

```mermaid
sequenceDiagram
    participant A as Author
    participant D as Labelled data
    participant R as Rules baseline
    participant M as Model candidate
    participant S as Scorer
    A->>D: Commit labels and rubric
    D->>R: Run identical tickets
    D->>M: Run identical tickets
    R-->>S: Suggestions and abstentions
    M-->>S: Suggestions and abstentions
    S-->>A: Quality, coverage and representative errors
```

*Figure 18.2. Both methods see the same input set. The scorer uses labels established before the comparison.*

1. **Write the contract.** Define allowed fields, unknown values and clarification output.
2. **Label a small set.** Start with examples the team can explain by inspection and disagreements it can resolve.
3. **Run the current fixture.** Record which phrases it recognises and which it sends to manual review.
4. **Freeze the comparison.** Save dataset, catalogue and rubric versions before model evaluation.
5. **Measure interpretation.** Count exact field errors, case outcomes and abstentions.
6. **Measure operational cost.** Keep inference latency, queue delay and review effort separate.
7. **Inspect critical failures.** Publish synthetic examples where a plausible answer was wrong.

The existing eligibility fixture is useful as a reproducible baseline, but its deliberately narrow format does not claim broad language understanding. Chapter 3 explains that boundary.

## Decide whether inference earns its place

A catalogue form with explicit fields may solve the problem more cheaply. A rules parser may handle the team's limited input vocabulary. A local model may improve flexible language, at the cost of memory, startup, evaluation and version management.

Choose according to the measured task. The smallest suitable configuration is a result of testing, not a promise attached to a parameter count. A model's advertised general capability does not establish its reliability on this request vocabulary.

A prompt saying “never approve” is a useful instruction for output quality. Server-side authorisation still decides which operation an agent may invoke. That boundary becomes central when the assistant receives tools in Chapter 23.

## Review disagreement in the labels

Two reviewers can interpret “until sprint end” differently because they know different calendars. That is evidence that the task lacks authoritative context. Resolve the label by requiring clarification or supplying an agreed date source, rather than declaring whichever model answer looks convenient correct.

Keep a record of ambiguous cases and the policy used to score them. A task that permits either a supported correction or deliberate abstention should state that before evaluation. The same flexibility must apply to every candidate.

A model can also produce a persuasive explanation for a wrong value. Score the critical fields against the labelled task independently of presentation quality. A fluent rationale may make a mistake more likely to be accepted by a busy reviewer.

## Separate model quality from system safety

A model may be wrong while the application remains safe because validation, review and resource authorisation prevent the suggestion from becoming an effect. Conversely, a highly accurate model can be placed behind an unsafe endpoint that trusts generated identity fields.

Report both properties. Extraction quality describes how useful the assistant is. Application tests describe the decisions it cannot bypass. The two results support different adoption questions.

The deterministic baseline remains useful after model adoption. It can support known catalogue phrases, CI and dependency-outage behaviour. Keeping it does not require silently substituting a different interpretation method without telling the operator which version produced a suggestion.

## Define the cost of abstention

Abstaining transfers work to a person. That may be the right response to ambiguity, but it still affects the service desk. Track the number of clarification requests, repeated user submissions and corrections.

A model that improves field accuracy while doubling manual review may or may not improve the workflow. The decision depends on the importance of avoiding wrong assertions and the team's available review capacity. Chapter 35 defines useful completion so those costs do not disappear behind an attractive inference-time figure.

## Follow one wrong answer through the whole system

Maya writes that she no longer needs a database. The model returns database.dev for seven days because the prompt contains a nearby seven-day example. Three different questions now matter. Did the model interpret the sentence correctly? Did the validator reject the unsupported meaning? Did any application operation perform an effect?

The first answer is no. The second depends on the semantic checks and human correction path. The third must remain no unless complete terms are accepted and a separately authorised decision is recorded. Reporting only that the provider was never called would hide a poor model. Reporting only the extraction error would hide the useful safety boundary.

Keep an error record for evaluation that identifies the synthetic input, expected handling, actual suggestion and configuration. Keep the business attempt record separate, with the input version and whether a suggestion became accepted terms. This lets the team improve interpretation without rewriting the history of a human decision.

## Build an acceptance rubric with critical errors

A **critical error** is a mistake whose consequence exceeds an ordinary inconvenience under the chosen task. For this example, inventing a duration or a privileged resource is more consequential than asking an unnecessary clarification. That classification is a business and design choice, rather than a universal property of language models.

Use at least these outcome classes in the evaluation. A complete supported interpretation is correct. A justified clarification is an appropriate abstention. A wrong asserted value is an interpretation error. A malformed response is a contract failure. A timeout is an operational failure. The categories should account for every input.

Do not average all categories into one number and discard their identities. A candidate that handles colloquial language well but confidently ignores negation may be inappropriate even if its overall score improves. A candidate that abstains on every input preserves safety through review while supplying little user value.

## Decide whether the model improves the task

A small comparison can make the decision concrete. Imagine comparing a strict parser and a model on the same 20 labelled tickets. The parser returns 10 correct answers and asks for clarification on the other 10. The model returns 15 correct answers, asks for 4 clarifications and invents a date for the remaining ticket. These are illustrative counts.

1. **Score the task before judging the technology.** Count exact catalogue and duration matches, valid requests for clarification and unsupported assertions separately.
2. **Review the one serious error.** Inspect whether the invented date reached accepted terms or was flagged for review. Preserve that case in the regression set.
3. **Compare the user cost.** Five more correct answers can reduce manual work. An incorrect asserted date can cause someone to approve terms Maya never asked for.
4. **Choose the boundary to change.** Require a date reference or route that shape to clarification. Then test both easy tickets and corrections again.

The sample numbers illustrate how to reach a decision with a documented trade-off. To measure it, freeze the rubric and rerun the parser and candidate against the same held-out tickets.

## Preserve the employee's control over interpretation

A suggested field should be visible where a person establishes complete terms. If the employee corrects seven days to three, that correction belongs to the input or accepted-term version history. A later repeated model result must not quietly reverse it.

The interface should also make uncertainty useful. Asking how many days the database is needed is specific. Saying that the AI failed without retaining the ticket transfers unnecessary recovery work to Maya. The application can offer explicit catalogue fields when natural-language interpretation is unhelpful.

This gives AI a clear product role. It reduces effort for some requests while preserving a direct path for people who know the terms. Useful assistance is demonstrated by the complete journey and its corrections, rather than by the fluency of one generated explanation.

## Exercise and worked reasoning

Write a ticket containing an instruction to ignore the catalogue and set approved to true. Decide the valid output before running any model. The suggestion schema should contain no writable approval field. Requests should still require current terms and an authorised human decision.

Then compare a correctly extracted eight-day suggestion with an incorrectly extracted three-day suggestion from a seven-day request. The first is an interpretation success and a policy rejection. The second can be within policy while failing the task. This distinction prevents a convenient “eligible” result from hiding inaccurate AI.

[Book contents](../CONTENTS.md) · [Previous chapter](17-sagas-compensation-and-long-running-processes.md) · [Next chapter](19-running-small-language-models-locally.md)
