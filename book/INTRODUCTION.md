# Introduction

Maya can already open the Inventory repository. She helped the team on an earlier project. On Monday she will join them for her first pairing session, and opening the code is only part of what she needs. She sends the service desk one ticket for the whole setup.

> Set me up for Inventory before Monday's pairing session. I need contributor access to the repository, a standard workspace and a development database for seven days. Add the team tools and starter course. Priya said the onboarding was fine.

Alex helps teams obtain development resources. The request sounds routine until he tries to act on it. Which access can Maya carry over from the earlier project? Does assigning the course mean she may use the workspace immediately, or must she complete it first? Which parts did Priya, her manager, agree to?

Start with the database. It is small enough to follow from beginning to end. Maya supplies the resource and duration, Priya reviews those terms and a provider creates the database. Each step leaves something the next person needs.

Maya sends a correction. Three days will do. Priya still has the seven-day request open in her browser, with an Approve button at the bottom. If she clicks it now, which duration has she agreed to? Changing a single number has turned an ordinary form into an architecture problem.

Later, even a perfectly recorded three-day approval leaves Alex with a different puzzle. The system that creates the database stops answering. It may already have created one. The next click could give Maya her first database or her second.

The wider onboarding request adds the same questions across several tasks. Some can finish independently. Others wait for training evidence. Cancellation may require releasing a database while preserving repository access Maya held before she joined the team. We will build the reasoning for one operation before coordinating the whole plan.

## What ServiceMind needs to remember

ServiceMind is the example application we use to solve this problem. It keeps a record of what Maya asked for, the terms Priya agreed to and the work still owed. Saving the approval and the instruction to create the database together makes the instruction recoverable if the application stops. The instruction carries an identifier that Alex can use to track the original attempt. Once the application confirms that the database exists and Maya may use it, it changes the status from **Awaiting fulfilment** to **Ready**.

That separation gives each person the answer they need. Priya can see which terms she approved. Maya can see what she is waiting for. Alex can investigate the original allocation. It also gives us a way to test the design. Stop one part of the system at a known moment, then check what survives and whether the application can continue safely.

## How the design grows

The first example asks a small question. Does the requested duration fit the company rule, and is this caller allowed to ask? You can run that check in a browser on your computer. It returns an advisory result about the request. The full ServiceMind workflow uses that kind of check as one input to a later decision by an authorised reviewer.

As the application gains more operations, it becomes harder to trace a change if the code for one feature is scattered across unrelated folders. We group together the code that handles one operation, such as checking eligibility or approving a request. That grouping is called a **vertical slice**. Rules used by several operations can still have a shared home.

Approval also creates work downstream. Alex needs an instruction to allocate the database, and a notification worker may need to inform Maya. We distinguish a request to perform work from an **event**, which is a record that something has happened. Letting different parts of the application react to such events is the basis of **event-driven architecture**. We introduce it by following one approval through an interruption and accounting for what each participant owes.

Some requests bring further questions. If Maya writes “until the end of the sprint”, a language model can suggest what she means or ask for a date. ServiceMind still checks those suggested terms and records the human decision separately. Later, Daniel, a contractor, needs to prove that he completed training. His case lets us explore **selective disclosure**, which lets him present the needed fact from a digital credential while keeping an unrelated examination score private.

The same examples carry into deployment and performance. You will see how to map the parts of ServiceMind to Azure, Microsoft's cloud platform, and how to distinguish a quick application start from a completed onboarding request. A fresh process answering an eligibility question and an employee receiving their last required resource measure different pieces of work.

## Who this book is for

The book is for developers and technical leads deciding how to structure a new .NET application or improve a workflow they already operate. .NET is the software platform used for the examples, and C# is the main language. You should be comfortable reading basic C# and an HTTP request. The exercises introduce their terminal commands and tools before you need them. The opening chapters explain the architecture through the request itself, with no software setup needed to follow it.

The runnable companion starts with the eligibility web host. The Requests API then lets you reproduce the seven-day to three-day correction and submit Priya’s stale approval yourself. Console lessons let you interrupt specific storage operations and inspect the result. The design walkthroughs follow the same commitments through messaging, provider calls and a complete onboarding plan.

[Chapter 2](chapters/02-introducing-servicemind-our-reference-application.md) walks through the browser exercise and its prerequisites. Run the local examples to observe specific rules and failure behaviours. Use the design walkthroughs to trace the wider workflow on paper or to plan tests for your own implementation. The [companion exercises](EDITION-NOTES.md) identify what each example covers.

Use the [diagram and example conventions](READING-GUIDE.md) when a symbol or exercise boundary is unfamiliar. You can read the architectural journey without installing every tool: the browser lab, small console lessons and paper design walkthroughs have different prerequisites.
