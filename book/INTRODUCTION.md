# Introduction

On her first morning with the Inventory engineering team, Maya is ready to test a change to the way the company counts stock. She needs a temporary database where she can try the change without touching live records. She enters a short request in the company service desk.

> I need a development database for seven days. My manager already approved it.

The request lands on Alex's desk. Alex creates development resources for the team. A seven-day database is within the company's rules, but he needs to know what Priya, Maya's manager, agreed to. Did she see the seven-day request or just agree that Maya should have somewhere to test?

Priya opens the request, reviews the terms and clicks **Approve**. Her screen confirms the decision. A few minutes later, Maya still has no database. Alex finds that the system responsible for creating it is temporarily unavailable. Maya can continue other onboarding tasks, but she needs a way to see whether her database is still coming. Priya should be able to close her browser without having to approve the same request tomorrow.

Now imagine the system comes back and creates the database, but its reply never reaches Alex's application. From Alex's side, the attempt has gone quiet. Sending the same instruction again might create a second database. Giving up might leave Maya without access to the first one. Before he tries again, Alex needs a way to look up the original attempt and establish what happened.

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

The book is for developers and technical leads deciding how to structure a new .NET application or improve a workflow they already operate. .NET is the software platform used for the examples, and C# is the main language. Familiarity with reading a small function and running a terminal command will help with the listings. The opening chapters explain the architecture through the request itself, with no software setup needed to follow it.

[Chapter 3](chapters/03-introducing-servicemind-our-reference-application.md) walks through the browser exercise and its prerequisites. Run the local examples to observe specific rules and failure behaviours. Use the design walkthroughs to trace the wider workflow on paper or to plan tests for your own implementation. The [companion exercises](EDITION-NOTES.md) identify what each example covers.
