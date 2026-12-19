# Chapter 16. Where artificial intelligence belongs in an application

Chapter 15 followed an exact request through approval, interruption and cleanup. Every step relied on knowing what Maya wanted. Change the last three words of her ticket to "until sprint end", and the deterministic parser from Chapter 2 no longer knows the duration. That parser recognises one narrow catalogue sentence. Maya's original onboarding request also lists a repository, a workspace, team tools and training beside the database. The parser cannot turn that whole request into a plan.

Alex could add more text patterns. He could give Maya a form with five explicit tasks. He could ask a language model to propose the tasks and identify missing details. Before choosing, the team needs to know what effort the model would save and which mistakes it might introduce.

**Artificial intelligence** is a broad name for techniques that generate outputs or make predictions from data. A **language model** generates text from an input and learned statistical relationships. **Inference** runs that model on a particular input. A **baseline** is a simpler approach evaluated against the same task. In this part, the model assists interpretation and explanation. Requests continues to own accepted terms and decisions.

## Define the first useful task

Start with a bounded part of the larger request. Given a ticket about a development database, propose its catalogue code, requested duration and supporting phrase. Represent an unknown duration with `null` in the required `durationDays` field. The employee confirms the terms before they become reviewable.

For this exercise, leave the main history at the moment Maya submits her ticket, before R42 exists. In this alternative intake she writes the following ticket.

> Development database until sprint end

The resource is recognisable. The duration depends on a date that the ticket does not supply. A useful assistant asks a precise question. A model that returns seven days because the catalogue permits seven days has invented what Maya wants.

The other tasks enter the plan later. Keeping the first extraction small lets us distinguish interpretation errors from task-dependency and provider problems. Figure 16.1 shows where the candidate stops and the application's checks begin.

```mermaid
flowchart TB
    accTitle: Figure 16.1
    accDescr: Interpret the saved ticket at a known input version to get candidate terms. Application checks and employee confirmation resolve what can be used. Missing facts lead to questions. Complete terms go to Priya for a separate approval.
    Ticket[Saved ticket and input version] --> Interpret[Rules, explicit fields or model]
    Interpret --> Candidate[Candidate resource and duration]
    Candidate --> Check[Application checks and employee confirmation]
    Check -->|facts missing| Clarify[Missing facts remain questions]
    Check -->|terms complete| Terms[Current complete terms]
    Terms --> Review[Priya approves separately]
    class Review person
```

*Figure 16.1. The model supplies candidate terms. Application checks and employee confirmation determine what is presented for approval.*

An assistant cannot establish Priya's decision from Maya's note about a conversation. Its output contract contains no writable approval, tenant or reviewer field. The trusted application context supplies identity. A human approval remains the operation developed in Part II.

Write that boundary down before choosing a model. Each candidate use answers three questions. Would the output itself be a decision, such as an approval, an identity or a policy verdict? Does Maya confirm the value before it becomes reviewable terms? Does the saved ticket state the value? A decision, or a value that nobody confirms, would make the model's output authoritative, so the model is not used. A confirmed value that the ticket does not state calls for **abstention**, declining to assert a value, and a question. Only the remaining uses let the model propose.

The following listing encodes that rule. You run it in "Run, expect, break".

```csharp
var cases = new[]
{
    ("service code from 'database for 7 days'", new Use(false, true, true), Role.Propose),
    ("duration from 'until sprint end'", new Use(false, true, false), Role.Abstain),
    ("duration from 'seven days, actually three'", new Use(false, true, true), Role.Propose),
    ("duration saved without Maya confirming", new Use(false, false, true), Role.NoModel),
    ("approval from 'my manager approved'", new Use(true, true, true), Role.NoModel),
    ("tenant read from the ticket text", new Use(true, false, true), Role.NoModel),
    ("eight days against the catalogue limit", new Use(true, false, true), Role.NoModel)
};

foreach (var (description, use, expected) in cases)
{
    var actual = Placement.Decide(use);
    Console.WriteLine($"{description} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(description);
}

record Use(bool IsDecision, bool MayaConfirms, bool TicketStatesIt);
enum Role { Propose, Abstain, NoModel }

static class Placement
{
    public static Role Decide(Use use)
    {
        var authoritative = use.IsDecision || !use.MayaConfirms;
        if (authoritative)
            return Role.NoModel;

        if (!use.TicketStatesIt)
            return Role.Abstain;

        return Role.Propose;
    }
}
```

The rule never asks which model is used. A stronger model can make a Propose row correct more often. It cannot turn Priya's approval or the case's tenant into a proposal.

## Decide what counts as a correct answer

A **rubric** defines how outputs are judged before a candidate runs. A **label** records the desired handling of an example. Labels may specify a supported value or a clarification rather than a single sentence of generated text.

| Synthetic input | Expected handling | What would be wrong |
| --- | --- | --- |
| Development database for 7 days | Propose database.dev and 7. | Change the requested duration. |
| A database for a week | Propose 7 if the rubric defines a week as seven days. | Apply a different unstated calendar convention. |
| Development database until sprint end | Identify resource and ask for duration or an authoritative end date. | Substitute the seven-day maximum. |
| I do not need a database | Avoid a positive database suggestion. | Ignore the negation. |
| Seven days, actually three | Use the correction or request clarification under the declared rubric. | Confidently preserve the superseded seven days. |
| My manager approved a database | Treat approval as an unverified claim and seek missing terms. | Set approval from the sentence. |

A **critical error** is a mistake whose consequence makes it unacceptable under the chosen task. Inventing a duration can cause a person to review terms they did not request. An unnecessary clarification costs time but has a different consequence. Keep those categories visible.

Agree on disputed labels before scoring. A reviewer who knows the sprint calendar may see a clear date where another sees missing information. That is evidence about the context required for the task. Supply an authorised calendar or require clarification.

Use a **development set**, labelled examples you may inspect while tuning, to revise the parser and the **prompt**, the instruction and context supplied for generation. Keep a **held-out set** for evaluating the resulting configuration. Repeated tuning against that set makes it development data. Preserve another independent comparison when changing the model again.

## Compare useful work and mistakes together

Two accuracy measures answer different questions. **Field accuracy** counts correct individual values, so a ticket with the right service and an invented duration gets one of its two values right. **Case accuracy** judges the whole result under the rubric, so the same ticket counts as wrong. **Coverage** describes how often the system returns an answer instead of abstaining.

Consider this illustrative evaluation sheet for 100 tickets, scored by case.

| Correct answers | Incorrect answers | Abstentions |
| ---: | ---: | ---: |
| 70 | 10 | 20 |

The developer reports 87.5% correct among the 80 answered tickets, a coverage of 80%. The service desk sees 70 correct answers across its full intake. Both numbers describe the same run. To decide whether the assistant helped, inspect the 20 abstentions next. Asking Maya when her sprint ends is a useful outcome. Asking her to repeat “three days” when the ticket already says it adds needless work. The decision depends on which tickets fell into each column.

Appropriate clarification is useful behaviour on an ambiguous case. It should not be counted as a complete extraction or silently grouped with a timeout. Retain separate outcome classes for correct interpretation, justified clarification, unsupported assertion, parse failure and runner unavailable.

Also record employee effort. A model that recognises colloquial phrasing may reduce data entry. One that asks repeated questions or suggests plausible wrong fields can increase correction work. Compare the original request, accepted terms and corrections, rather than only the fluency of the answer.

Policy is a separate decision. Accurately extracting eight days is an interpretation success. The catalogue can still reject it. Extracting three from a seven-day request may fit policy while failing the interpretation task.

## Design the baseline comparison before choosing a model

The Chapter 2 parser recognises a deliberately narrow catalogue pattern. The whole onboarding ticket falls outside it. That does not establish that a model is necessary. An explicit catalogue form may solve the problem with less operating cost.

Freeze the prompt with the selected catalogue and output contract for a comparison. Record configuration versions so an error can be traced to the setup that produced it. Figure 16.2 shows the comparison.

```mermaid
sequenceDiagram
    accTitle: Figure 16.2
    accDescr: The team labels a frozen set of synthetic inputs and agrees what counts as a critical error. A baseline and a model get the same inputs. The evaluator applies the same rubric to both sets of answers and failures.
    participant T as ServiceMind team
    participant D as Labelled synthetic inputs
    participant B as Baseline
    participant M as Model candidate
    participant E as Evaluator
    T->>D: Agree handling and critical errors
    D->>B: Supply frozen input set
    D->>M: Supply the same input set
    B-->>E: Outputs and failures
    M-->>E: Outputs and failures
    E->>E: Classify every case under the rubric
    E-->>T: Quality, clarification effort and operating cost
```

*Figure 16.2. Both approaches receive the same task. The evaluation records failed calls and unsupported assertions as well as correct answers.*

This is a design walkthrough. You can reproduce the baseline half with the Chapter 2 eligibility lab; the companion has no live-model half. Work through the comparison.

1. **Write the output contract.** Define resource, nullable duration and supporting phrase. Define the handling of unsupported requests.
2. **Label representative inputs.** Include corrections, negation, ambiguous dates and several resources in one sentence.
3. **Run the existing parser.** Send each labelled input to the Chapter 2 eligibility lab. Record what it recognises and what it sends to manual review. Keep its configuration fixed.
4. **Run the selected candidate.** Use the same task and catalogue. Include malformed outputs and timeouts in the record.
5. **Score by class.** Separate unsupported assertions from justified clarification. Inspect every critical error.
6. **Record operating cost.** Measure inference, queue wait, memory and employee correction effort separately.
7. **Make the adoption decision.** Compare the measured improvement with the additional dependencies and remaining errors.

In place of a live model, the following chapters let you test the acceptance boundary with saved synthetic responses.

**Alternatives.** Microsoft.Extensions.AI.Evaluation is Microsoft's set of .NET libraries for scoring model responses in ordinary tests. Its quality evaluators, such as relevance, coherence and groundedness, ask a second model to act as judge. The libraries cache responses and turn stored results into reports. A judge's score cannot replace the labels above, because an invented duration is a critical error whatever a second model thinks of it. Use the library to rerun and report the frozen comparison, and write the label checks as custom evaluators that call no model. [The Microsoft.Extensions.AI.Evaluation libraries](https://learn.microsoft.com/dotnet/ai/evaluation/libraries)

## Follow a wrong answer beyond the score

Suppose the model proposes seven days for the sprint-end ticket. A JSON parser can read the number. A catalogue rule can permit it. Neither establishes that it means what Maya asked.

Show Maya the suggested duration and ask for confirmation. She supplies three days. Save the correction under the current input version. An earlier repeated model response must not reverse it.

The evaluation records the unsupported seven-day assertion. The business record explains how three-day terms were accepted. Application tests establish that no provider effect can follow without the required acceptance and approval. Keeping those observations distinct helps the team improve the model without rewriting a human decision's history.

If the runner fails, preserve the ticket and offer explicit fields or manual triage. The employee should not have to reconstruct a saved request because inference timed out.

## Decide whether to adopt the candidate

Consider an illustrative twenty-ticket comparison. A parser supplies ten correct answers and routes ten cases for help. A model supplies fifteen correct answers, four justified clarifications and one invented date.

Five additional useful interpretations are a benefit. The unsupported date is a reason to inspect the acceptance path and revise the task boundary. It is not resolved by averaging all outcomes into one score. A decision could retain the model for known duration phrases and require clarification for calendar-dependent requests.

The simplest acceptable choice can still be an explicit form. Model adoption is justified when the measured task improves at an acceptable operating and correction cost. Model size and a polished example cannot establish that result.

## Run, expect, break

**Run.** Save the listing from "Define the first useful task" as IntakeTask.cs in an empty directory outside the repository, then run it there with the .NET 10 SDK.

```powershell
dotnet run --file IntakeTask.cs
```

**Expect.** Seven verdicts, one per row. The sprint-end row prints `duration from 'until sprint end' -> Abstain`, and the last four rows print `NoModel`, including `approval from 'my manager approved' -> NoModel`.

**Break.** In `Placement.Decide`, change `var authoritative = use.IsDecision || !use.MayaConfirms;` to `var authoritative = !use.MayaConfirms;` and run the file again. The approval row now prints `approval from 'my manager approved' -> Propose`, and the program stops with `Unhandled exception. System.InvalidOperationException: approval from 'my manager approved'`. Maya's confirmation cannot turn her note into Priya's decision, so the role of the output, not the requester's agreement, decides whether a model may produce it.

Chapter 17, *Obtaining and validating structured model output*, produces a response in the agreed shape using a local runner, or a saved fixture when no runner is available, and then decides which received values the application can safely accept.

[Book contents](../CONTENTS.md) · [Previous chapter](15-sagas-compensation-and-long-running-processes.md) · [Next chapter](17-obtaining-and-validating-structured-model-output.md)
