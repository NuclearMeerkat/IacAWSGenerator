# Agent workflow plan

Proposed on 8 December 2026, on branch `feat/agent-workflow`, after the measurement work on
`feat/functional-score` landed on `main`.

The posture changes with this plan. Everything before it was aimed at making `results.csv`
trustworthy. This is aimed at making the tool work: a person points `iacagent` at a problem and at a
directory that may already contain Terraform, and gets a configuration they can apply. The benchmark
becomes the instrument that checks we did not make it worse, not the thing being satisfied.

Each item names the file it touches so the plan can be checked rather than taken on trust. Item IDs
in `docs/backlog.md` are referenced where this plan resolves one.

---

## 0. Four rules this plan does not break

These are decided, not open. They exist because each one is load-bearing somewhere else.

**R1. Only the developer writes Terraform.** In every profile, in every stage. Advisors, reviewers
and the orchestrator return text and data; the host persists it. If two agents could write files, a
quality difference between profiles could no longer be attributed to coordination, and
`WorkspaceFiles.Merge` would have no single owner to merge against.

**R2. No agent touches the filesystem.** An agent stays a pure function
`AgentContext -> AgentResult`. The host is the only reader and the only writer of `.iacagent/`, of
the workspace, and of the output directory. This is what keeps agents testable without a disk, keeps
every byte that reaches a model inside `Redactor`, and keeps a run reproducible from `run.json`.
When the orchestrator "decides which context to give", it *names* context in a brief; the host
resolves names to content. It never hands an agent a path to go and read.

**R3. The gates still decide.** A reviewer may request one revision. It can never approve, never
skip a gate, and never reorder one. `AGENTS.md` section 1 is unchanged by this plan.

**R4. The host enforces limits, not the prompts.** A round cap is a counter in the host, not a
sentence in a Markdown file. Same for the single refinement pass. A prompt rule that the model can
ignore is not a limit.

**R5. This is an AWS infrastructure tool, not a programming tool.** It produces Terraform for AWS,
and the supporting files a resource needs in order to exist — a Lambda handler is in scope because
`aws_lambda_function` cannot be deployed without one. It is not in scope to write application logic,
business rules, a frontend, a non-AWS target, or anything that is not infrastructure-as-code for AWS.

The orchestrator owns this boundary, because it is the only agent that reads the user's request
before any work starts. Three cases, decided 8 December:

- **Partly out of scope** — infrastructure plus application logic. Build the infrastructure, write
  the handler, and state plainly which part is not what the tool is for.
- **Fully out of scope** — another cloud, a frontend, a program. Decline in one sentence that also
  names what the tool does do, and stop. No counter-offer.
- **Handler code** — the tool attempts what was asked rather than always stubbing it, but it first
  says, once and without hedging, that writing application logic is not what it is for and that no
  gate checks that code. Keep it as small as the request allows.

That last case is a deliberate trade. The gates see Terraform: `terraform validate` and Checkov read
a Lambda body as a string, so any logic inside it is unverified by construction. The tool may still
write it — refusing would be unhelpful — but it must never let the user believe that passing gates
means the code inside the handler was checked. The declaration is the mitigation, so it belongs in
the run output, not only in a prompt.

---

## 1. Core contract changes

Two records widen. No new extension point: `IAgent` keeps its single method, so the five extension
points in `AGENTS.md` section 2 stay five.

`src/IacAgent.Core/AgentContext.cs`

```csharp
public sealed record AgentContext(
    string Prompt,
    bool AutoApprove,
    string? RequirementsJson = null,
    Artifact? Artifact = null,
    IReadOnlyList<GateResult>? GateResults = null,
    IReadOnlyList<string>? OtherFiles = null,
    string? DesignNotes = null,
    string? Brief = null,                        // new: this agent's task from the orchestrator
    ExistingConfiguration? Existing = null,      // new: what is already in the directory
    IReadOnlyList<string>? Assumptions = null,   // new: what has been assumed so far this run
    CostBreakdown? Cost = null,                  // new: infracost figures, for FinOps
    IReadOnlyList<GateIssue>? Advisory = null);  // new: advisory findings, for security review
```

`src/IacAgent.Core/AgentResult.cs` gains one field:

```csharp
    bool RequestsRevision = false);   // new: a reviewer asking for one more pass
```

No `Questions` on `AgentResult`, and no answer-plumbing on `AgentContext`. Only the orchestrator asks
the user, and it already returns `questions` today
(`Trio/OrchestratorAgent.cs`, `OrchestratorReply`). What the other agents need is the opposite of an
ask — a way to proceed without one, which is `Assumptions` flowing forward. See section 4.

Plus two new records in `Core`: `ExistingConfiguration` (resource inventory plus the files the run
may not modify) and `CostBreakdown` (per-resource monthly figures). Both are data only, per the
rule that `Core` holds no logic.

All of the fields land in step 1 even though `Brief` is not populated until step 9 and `Cost` not
until step 7. They are optional positional parameters on a record: widening the contract once costs
nothing and keeps `Core` from being edited five more times, whereas an agent reading a field nobody
sets just sees null.

**Also fixes backlog A1 in the same change.** `TerraformReply.UserMessage:15` becomes prompt *and*
requirements *and* brief, never one or the other; `Full/AdviceAgent.cs:20` the same. The brief adds
context, it never replaces the user's words — otherwise any requirement the orchestrator drops is
invisible downstream forever, and a coordination failure is indistinguishable from a generation
failure.

---

## 2. The `.iacagent/` directory

### Layout

Lives at the project root, beside the `.tf` files. Distinct from the temp workspace
(`%TEMP%/iacagent/<runId>`, created in `Pipeline/RunWorkspace.cs`), which stays as it is — a run
still assembles in private and publishes at the end.

```
.iacagent/
  README.md               what each of these files is, so the user can decide what to commit
  context/
    project.json      D   root module path, provider pins, backend, Terraform version   [step 2]
    requirements.json     orchestrator output, the current understanding of the goal     [step 1]
    inventory.json    d   resources, variables, outputs, data and modules found in .tf   [step 2]
    findings.json     d   analyse output, with stable ids and the hash they were found at [step 4]
    usage.json        D   declared load profile (requests/month, storage GB, ...)         [step 7]
    decisions.md      D   append-only: questions asked, answers given, assumptions taken  [step 1]
    briefs/<agent>.md     per-agent brief, one file per downstream agent                  [step 9]
  runs/
    <runId>/              run.json, escalation.md, review.md, the generated files         [later]
  cache/
    scan-<hash>.json      checkov/trivy/infracost output keyed by file content            [step 7]
```

`runs/` is marked later on purpose: those four things are published into `--out` today and
`BenchmarkCommand` reads them from there, so relocating them is its own change rather than a side
effect of this one.

`D` is declared state — lost if deleted. `d` is derived — a cache, regenerated from the `.tf` files
in milliseconds. The bracketed step is where each file first appears, per section 9; only
`requirements.json`, `decisions.md` and `runs/` exist after step 1.

### Who may access it

| Actor | `context/` | `runs/` | `cache/` |
|---|---|---|---|
| Host | read + write | write | read + write |
| Orchestrator | receives all of it; proposes writes | no | no |
| Developer | receives requirements, brief, inventory | no | no |
| Advisor / Reviewer | receives its own brief and what the orchestrator named | no | no |
| User | hand-editable; `usage.json` especially | read | ignore |

By R2 the agents are in the "receives" column only. A proposed write comes back in `AgentResult` and
the host decides whether to persist it.

**What goes into git is the user's decision, not the tool's** (decision 10). The tool writes no
`.gitignore` of its own; it writes `.iacagent/README.md` explaining what each part is, and the user
chooses. `context/` is the part worth committing if they want a record of why the infrastructure
looks the way it does — `decisions.md` in particular is how the tool stops re-asking a question that
was answered last week. `runs/` and `cache/` are the parts most people will ignore.

Nothing in here ever holds a credential, and that is a rule rather than an observation: this
directory may end up in git, and `Redactor` only covers what goes *to a model*, not what is written
to disk. Anything persisted from a model reply passes through `Redactor` first.

The path guard in `RunWorkspace.TryInside` is a security control — it blocks `..`, rooted paths and
`.terraform/`. Extending what gets published must extend the whitelist, never loosen the guard.

### Naming

You wrote `.iacgenerator`. I propose `.iacagent/` to match the binary name and `iacagent.json`
(`Cli/SettingsLoader.cs:15`). Your call; it is a constant in one place either way.

---

## 3. Mode is visible to every agent

*Step 1. Done — `Plugins.Agents/TaskText.cs`.*

Today only the orchestrator knows. `Trio/OrchestratorAgent.cs:116` writes `Auto-approve: {bool}`
into its user message; no other agent is told anything, so the developer and the advisors cannot
behave differently in a benchmark run than in a human one, and cannot know whether an open decision
they flag has any chance of reaching a person.

Change: a `ChatText` helper prepends one line to every agent's user message.

```
Mode: auto          # nothing you record can reach a person; choose and declare every default
Mode: interactive   # the orchestrator may take a decision to the user between iterations
```

Named modes rather than `Auto-approve: True`, because a model reads the former as an instruction and
the latter as a field. Every prompt gains the matching rule. For agents other than the orchestrator
that rule is the same in both modes — choose, then declare it — because by section 4 they never ask
either way. What the mode tells them is whether declaring it can still change anything.

---

## 4. Only the orchestrator asks, at the top of an iteration

### The rule

**No agent other than the orchestrator ever asks anything.** An agent that cannot decide something
does not stop and wait: it proceeds with its best choice and *declares it* as an assumption. The
orchestrator re-enters at the top of the next iteration, reads what has accumulated — assumptions,
gate results, advisory findings, cost, the files as they stand — and decides whether anything there
needs a person.

This is cheaper and simpler than a per-agent ask, for a reason worth recording: uncertainty travels
as a signal rather than a blocking call. `AgentResult.Assumptions` already exists and already flows
to the host, so the channel costs nothing, no agent needs a second call, and no agent has to know
what is or is not worth a human's time. Judging that is the orchestrator's job, and only the
orchestrator has the whole picture.

### Shape

```
iteration 1   Orchestrator (understand goal, brief, maybe ask)  ← the call that exists today
              Developer  ->  GATES

iteration 2+  Orchestrator review  ──┐  reads: assumptions so far, gate results,
                                     │         advisory findings, cost, current files
                                     │  may: revise requirements, rewrite a brief,
                                     │       ask the user, or do nothing
              Developer  <───────────┘
              GATES
```

### When it runs

An extra `Strong`-tier call per iteration is not free — the 7 December `full` run took four
iterations — so the host triggers the review rather than running it unconditionally. Rules, all
host-side (R4):

- **Never on iteration 1.** The orchestrator has just run; it has nothing new.
- **From iteration 2**, only when something changed that it could act on: a gate failed, new
  assumptions were recorded, or a reviewer set `RequestsRevision`.
- Otherwise skip, and the loop behaves exactly as it does today.

### When it asks

Questions are the exception, not the ritual. Today's `Prompts/Orchestrator.md` encourages them; the
new rule inverts that — **decide by default, ask only when the decision is the user's to make.**
"When a user decision is needed" has to be concrete or a model will either never ask or ask
constantly, so the prompt names the cases:

Ask when:
- the choice moves cost by an order of magnitude (REST versus HTTP API Gateway is roughly a 3.5x
  swing on that line — measured, `docs/backlog.md` E1);
- the action is irreversible or destructive, which in an existing directory means replacing or
  removing a resource the run did not create;
- the prompt is genuinely ambiguous: two readings are both plausible and produce different
  infrastructure;
- a security-posture tradeoff is left open by the policy rather than settled by it.

Do not ask about: naming, region when one is implied, log retention, tags, or anything a re-run
would fix. Never re-ask anything already in `context/decisions.md`.

### Limits and degradation

- At most one question round per iteration, and a run total capped at the existing
  `MaxClarificationRounds` (3, `OrchestratorAgent.cs:11`). Counter in the host.
- **Auto mode still runs the review**, it just cannot ask: open decisions get a default plus a
  recorded assumption. This is the part that matters for the thesis — see below.
- Mid-loop questions must degrade gracefully, because by iteration 3 the user may have walked away.
  `IUserInteraction.AskAsync` already returns null when prompting is unavailable and
  `OrchestratorAgent` already treats that as "keep the defaults"
  (`RunAsync_CannotPrompt_KeepsDefaultsAndMakesNoFollowUpCall`). That path now carries real weight,
  so it stays exactly as it is.
- Every question, answer and assumed default appends to `context/decisions.md`. This is already how
  `OrchestratorAgent.Finish` builds its assumption strings; it now persists them instead of only
  reporting them.

### Why this is the most valuable step in the plan

It resolves backlog A4 — "no agent except the developer ever sees a gate result" — and it does more
than that. In auto mode the per-iteration orchestrator call is a **re-planning step**: when validate
fails three times on the same error, something other than the developer can now change the plan
rather than the code. On 7 December `full` oscillated 2 → 6 → 2 → 0 blocking issues across four
iterations with no mechanism capable of stepping back.

That is the first thing in this system a multi-agent profile can structurally do that `solo` cannot.
Everything else so far — a requirements step, two advisory paragraphs, a document nobody reads —
`solo` could in principle do in one prompt. A re-planner inside the repair loop it cannot.

### What this removes from the plan

`Pipeline/Clarification.cs` is no longer needed, and neither is the fan-in it existed to manage. The
orchestrator keeps its single `RunAsync`; `RepairLoop` finds it by role the way it already finds
developers and reviewers (`RepairLoop.cs:29`, `:181`), so no signature changes. Net effect on
section 1: three fields deleted, one added.

---

## 5. The orchestrator as dispatcher

*Step 9 — not in the spine. The re-planning half of this section is step 5; the briefs are not.*

`Prompts/Orchestrator.md` is rewritten around three jobs rather than one.

1. **Understand the goal.** The dialogue machinery already exists and works — three rounds,
   `advice` shown before the first question, answers overriding defaults
   (`OrchestratorAgent.cs:32-67`). Unchanged, except that asking becomes the exception rather than
   the default (section 4).
2. **Brief each downstream agent.** New output: a `briefs` object keyed by agent name, each a short
   concrete task — what to achieve, what context applies, what not to do — plus `context`, naming
   which parts of `.iacagent/context/` that agent should receive.
3. **Re-plan between iterations.** The review pass from section 4: read what came back, revise the
   requirements or a single brief, escalate to the user only when the decision is theirs. This is
   the same agent and the same `RunAsync`; what differs is what the host puts in the context.

Requirements JSON grows from `{summary, region, resources[]}` to add `usage`, `existing`
(greenfield / extend / adopt) and `constraints`. Model tier stays `Strong`: with job 3 it becomes
the reasoning-heaviest role in the system, and the only one that sees the whole run.

The brief is additive (section 1). The orchestrator decides *what else* an agent sees, never whether
it sees the user's prompt.

---

## 6. Existing infrastructure

The largest item, and the one that turns this from a generator into a tool. Four distinct
capabilities, in increasing cost — the first two are reachable now, the last two need AWS
credentials and belong to a later milestone.

| | Capability | Needs |
|---|---|---|
| E-a | Extend Terraform we generated earlier | HCL read, ownership model |
| E-b | Extend Terraform someone else wrote | the same, plus variables/modules/backend awareness |
| E-c | Adopt live AWS resources not under Terraform | AWS credentials, discovery, `import` blocks |
| E-d | Know what a change would destroy | credentials, a real backend, `terraform plan` |

### Do now: E-a and E-b

The parser already exists. `Recording/HclReader.cs`, `HclCursor.cs`, `TerraformResource.cs` and
`TerraformResourceInventory.cs` were written for intent checking and are exactly what is needed to
read a directory that is already there. They move out of `Recording/` into a shared host namespace,
because the pipeline will now depend on them and `Benchmark` must not become a dependency of
`Pipeline`.

Flow: on start, if the output directory contains `.tf` files, the host reads them into an
`ExistingConfiguration` and writes `context/inventory.json`. The orchestrator receives the inventory
and classifies the request as extend-or-create. The developer receives the inventory plus the full
content of files it may modify, and resource names only for the rest — which is what
`AgentContext.OtherFiles` already means, now with a real reason to be non-trivial (backlog B3).

### The ownership model, which is the part that will bite

**The pre-existing set is a snapshot taken once, before the first developer call, and frozen for the
whole run.** This single rule is what makes the model work, and getting it wrong produces an absurd
failure: if "pre-existing" meant "whatever is in the directory now", then on a greenfield run
iteration 1 would write `main.tf`, and iteration 2 would see it as somebody else's infrastructure and
start asking permission to modify what it had just written seconds earlier. Ownership is decided by
*when a thing came into being*, never by *what is on disk at the moment of asking*.

Three categories follow, and every rule about asking derives from them:

| Category | Modify? | Destroy or replace? |
|---|---|---|
| Created by this run, any iteration | freely | freely |
| Pre-existing, named in the request | yes | ask, once |
| Pre-existing, not named | no — report instead | never |

Note what this removes: there is no need to detect whether the user "asked for an edit". A resource
this run created is always fair game; a resource that existed before is protected whether the request
mentioned editing or not. The protection comes from the snapshot, not from reading the user's
intent — which is the only way it can be reliable.

Three things break today the moment the directory is not empty, all three in the repair loop:

1. **Checkov reports findings on files the user never asked us to touch.** `RepairLoop` feeds every
   blocking issue to the developer, so it would start rewriting a colleague's `vpc.tf` to clear a
   finding that predates the run. Fix: `ExistingConfiguration` carries the owned-file set, and
   `TerraformReply` sends as blocking only the issues inside it. Unowned findings become advisory —
   reported, never repaired silently.
2. **`WorkspaceFiles.ReplaceTerraformFiles` replaces.** Against an existing directory that is data
   loss. It must merge by path and refuse to delete a file the run did not write.
3. **`terraform init` against an existing backend block** will try to reach a real backend. The gate
   runs with the backend overridden to local, and a changed backend is reported rather than
   initialised.

### `iacagent init`

A fifth command beside `generate`, `doctor`, `review` and `bench`. It separates understanding
existing infrastructure from changing it, which is also the only point at which the project-level
questions make sense to ask.

Three jobs: parse every `.tf` in the target directory **deterministically, with no model call**; ask
the project-level questions once (which root module, the load tier); write `.iacagent/`. It touches
no `.tf` file and contacts no backend, and its output says so — the name sits uncomfortably close to
`terraform init`, which does the opposite.

`generate` runs the same step itself when the directory holds `.tf` files and no `.iacagent/` exists
(decided 8 December), prints what it found, and asks for confirmation before modifying anything
unless `--auto-approve` is set. An empty directory needs no init and behaves exactly as today —
greenfield must not acquire ceremony.

Re-running `init` over an existing `.iacagent/` refreshes the derived parts and leaves the declared
parts alone; `--reset` discards both. This matters because of the distinction the command forces:

| | Example | If deleted | Goes stale? |
|---|---|---|---|
| **Derived** | `inventory.json` | regenerated in milliseconds | yes — it is a cache |
| **Declared** | `usage.json`, the root-module choice, `decisions.md` | **lost** | no — it is the source |

The `.tf` files are always the truth about what is declared, so `generate` stores a content hash and
re-parses silently when they have changed. Somebody will edit a `.tf` by hand, and a stale inventory
would have the developer working from a picture that is wrong. The same reasoning keeps a model out
of `init`: an LLM summary of the existing infrastructure would be pleasant context and would go
stale the moment a file changed, leaving two descriptions of reality that disagree.

### `iacagent analyse`

Read-only by construction, not by promise: **a profile with no `AgentRole.Developer`.** `RepairLoop`
then has nobody to ask, nothing can write Terraform, and the gates have nothing to gate. The
Architect, Security and FinOps agents become the answerers, reading the inventory, the Checkov and
Trivy findings, and the infracost breakdown.

Why an explicit command rather than inferring intent from the prompt: the error is asymmetric.
Mistaking a change request for a question wastes a run; mistaking a question for a change request
modifies real infrastructure. A model's classification is a hint, a missing agent is a guarantee, and
the guarantee belongs on the side where the damage is.

Inference still earns its place as a convenience. When the orchestrator reads a `generate` prompt
that is plainly a question, it answers it and briefs nobody — a `generate` run that changes nothing
is a legitimate outcome, and it can suggest `analyse` for next time. The reverse, an `analyse` run
that changes something, is structurally impossible.

`review` already exists and explains a plan and its Checkov findings; `analyse` is the project-level
version of the same idea, and should share whatever it can.

### Analyse, then fix

The obvious thing to want after an analysis is to act on it. That must not be done by letting
`analyse` write, which would spend the guarantee the command exists for. It is a **handoff**: the
findings are persisted with stable ids, and fixing one is an ordinary `generate` run.

```
$ iacagent analyse
  ...
  F2  aws_s3_bucket.uploads allows public ACLs            (no public access block declared)
  F5  aws_sqs_queue.events is unencrypted
  F7  two log groups have no retention — $6.00/month of the $16.66

  Fix one with:  iacagent generate --fix F2
```

Interactively it may also ask — "fix F2 now?" — and on yes start a `generate` run: a new run, a new
profile that has a developer, a new ownership snapshot, the gates in front of the result. The
guarantee holds because that genuinely is a separate run, not `analyse` growing the ability to write.

Three rules make the handoff safe.

**A finding is a request, not a patch.** `--fix F2` feeds the orchestrator "the uploads bucket allows
public ACLs", not "add an `aws_s3_bucket_public_access_block`". The orchestrator plans it, the
developer implements it, the gates check it. If findings were applied as patches, `analyse` would
become an autofix tool whose output bypasses the whole pipeline — and the project's one hard rule is
that the gates decide.

**Selecting a finding is how a pre-existing resource gets named.** It promotes that resource from
category 3 (never modify, report only) to category 2 (modify yes, destroy asks once) in the ownership
table above. The user choosing `F2` *is* the authorisation, which is exactly what category 2 wants,
and it needs no new mechanism.

**Findings are derived, so they can go stale.** Each one records the content hash of the files it was
found in. `--fix` re-scans before acting rather than trusting a finding from last week, per the
derived-versus-declared rule in `init`.

This shape is the normal one for tools people trust with real infrastructure — `plan` then `apply`,
`npm audit` then `npm audit fix`, `status` then `add`. Read and write are separate commands with a
cheap handoff between them. A single command that analyses and then quietly changes things is the
unusual design, and the reason it is unusual is that nobody can tell, afterwards, which half did
what.

### Later: E-c and E-d

**E-d is promoted.** If supporting existing infrastructure is a headline capability, a gate that
fails on an undeclared destroy is not a nice-to-have: configuration says what is *declared*, and only
state says what *exists*, so without it the tool can never tell a user that a change will destroy
their database. The cheap first version needs no credentials — `terraform plan -refresh=false`
against an existing local state file gives real destroy detection. Reading the account stays behind
an explicit flag.

E-c (adopting live resources not under Terraform) needs a discovery agent and stays out of scope.
Both are named here so the context contract in section 1 does not change again when they arrive.

### Prompts stop assuming greenfield

`Prompts/Developer.md` and `Prompts/Solo.md` currently open with "You write AWS Terraform" and
describe one shot at a fresh directory. They gain the extend case: use what exists, match its naming
and variable style, add the smallest change that meets the requirement, never restate a resource that
is already declared, never remove one you were not asked about.

---

## 7. Advisors move to where the data is

*Step 8 — not in the spine.*

The ordering problem, stated plainly: advisors run before the developer
(`PipelineRunner.RunAdvisorsAsync:207`), so when FinOps is asked to explain cost there is no
Terraform to price, and when the security reviewer runs it is after the gates already passed
(`RepairLoop.cs:39`) with no file content and no power to change anything. Both of your requirements
need the stage to move.

```
Orchestrator  ── brief ──►  Architect (Advisor, pre-write: shape only)
     ▲                           │
     │                      Developer  ──►  GATES  ──►  advisory scan
     │                           ▲                      (checkov advisory, trivy, infracost)
     │                           │                           │
     │                           │                      Security review  +  FinOps review
     │                           │                      (Reviewer)          (Reviewer)
     │                           └── at most one revision ───┘
     │                                                        │
     └──── gate failure, new assumptions, or RequestsRevision ┤   (section 4)
                                                           accept
```

The orchestrator closing the loop is section 4's review pass. A reviewer's `RequestsRevision` is one
of its three triggers, so a cost or security objection can either go straight back to the developer
or cause the plan to change — which it is, is the orchestrator's call, and that is the point of
having one.

Mechanics:

- FinOps changes role from `Advisor` to `Reviewer` in `Full/FullProfile.cs`. No new `AgentRole`.
- `RepairLoop.RunReviewerAsync` currently takes `FirstOrDefault` reviewer; it becomes a loop over
  all of them, and runs whether or not advisory issues exist (it currently returns early at
  `RepairLoop.cs:182`).
- A reviewer setting `RequestsRevision` sends the artifact back to the developer **once**. Counter
  in the host (R4).
- **Roll back to last good.** If the revised artifact fails a gate, keep the accepted one. There is
  no such concept in the loop today — `state.Files` is overwritten each turn — and without it a
  cosmetic refinement can turn a passing run into a failing one. This is a prerequisite for the
  revision pass, not a nicety.
- The cost and scan readers move out of `Benchmark/` (`MonthlyCostReader.cs`,
  `MisconfigScanner.cs`) into a host service that the pipeline and the benchmark both call. Trivy
  becomes a host component rather than a benchmark-only one — as an **advisory scanner, not a
  gate**, because the gate set is fixed and Trivy's calibration (backlog B4) is not yet fit to
  block.
- `Prompts/SecurityReviewer.md` is rewritten from its current three lines (backlog C3) to carry what
  you asked for: both scanners' findings, and the known weaknesses of each — Checkov's free tier
  leaves severity empty so most findings default to `Low`; Trivy's S3 access-block family reports
  one missing resource as four HIGH findings and its CMK checks demand a customer-managed key that
  `baseline` deliberately leaves advisory. Standing rule: prefer an attribute fix, never propose a
  new resource type to silence a check, and say when a finding does not apply to this design.

---

## 7A. The checkers as tools

*Step 5a — before the orchestrator review, because a developer that can check its own draft changes
what the re-planner sees.*

The same binaries the gates run, also offered to agents as functions they can call while drafting.
`Microsoft.Extensions.AI` 10.11.0 is already referenced, so this is `AIFunctionFactory.Create`,
`ChatOptions.Tools` and `.UseFunctionInvocation()` — no new dependency.

**Tools do not replace the gates, and the gates do not become optional.** A gate gives a verdict and
decides acceptance; a tool answers a question and decides nothing. Three things follow that the gates
structurally cannot do: check before submitting rather than after, answer a targeted question about
one file or one attribute, and answer a question about something that is not a gate at all. If the
tools work the gates pass on the first run and become a receipt rather than a feedback loop — which
is the point, and it is what keeps `V`, reproducibility and `--budget` intact.

### The tools

*Revised 9 December after the pilot.* The first design had six tools, including `validate`,
`scan_security` and `estimate_cost` for several roles. Reviewers run after the gates and are handed
their findings, so those checkers only repeated a verdict the agent already had. The rule now: **a
tool exists only to give an agent something its input does not contain** — a preview of a verdict
nobody has given yet, or data it cannot otherwise see.

| Tool | What it answers | Notes |
|---|---|---|
| `check(files)` | what would the gates say about this draft | every gate, in order, on the draft laid over a scratch copy of the workspace as the host will merge it, at the task's usage load; only blocking issues are reported, as a repair would send them; submits nothing |
| `resource_schema(type, attribute)` | is this argument supported at this provider version | **host-parsed**, see below |
| `read_project_file(path)` | what is actually in this existing file | path checked against the frozen snapshot; not offered when the project had no files |
| `plan()` | would this change destroy anything | **not a tool** — see below |

`resource_schema` is the highest-value one, because it closes both observed systematic failures:
`tags` on `aws_api_gateway_deployment` under a pinned provider 4.x (6 December, solo) and
`filebase64sha256` on a zip nothing creates (4 December, all profiles). No prompt rule can carry the
AWS provider schema; a lookup can. The catch is that the raw schema is tens of megabytes of JSON, so
the tool must be a host-parsed *query* returning three lines — `"not supported; added in 5.0"` — and
never the document.

`plan()` is deliberately not a tool. Destroy detection is an acceptance question, needed on a
schedule rather than on demand, so the host runs it and puts the result in the orchestrator's review
context. A tool would let an agent decide when safety gets checked.

### Who gets what

| | Orchestrator | Architect | Developer | Security | FinOps |
|---|---|---|---|---|---|
| `check(files)` | – | – | **yes** | – | – |
| `resource_schema()` | – | – | **yes** | yes | – |
| `read_project_file()` | yes | yes | yes | yes | yes |

`read_project_file` is offered only when the project had files before the run. On a new project only
the developer has tools, so the arm with tools differs from the arm without in exactly one thing: the
developer can see the gates' verdict before it answers. The reasoning below is the original design,
kept for the record; where it argues for a checker on another role, the revision above replaces it.

Why each of the less obvious ones:

- **Orchestrator gets `resource_schema`** so it can ask a grounded question instead of a speculative
  one. Decision 5 says a provider-pin conflict goes to the user; without a schema lookup it cannot
  know a conflict exists.
- **Orchestrator and Architect get `read_project_file`** because a brief for an existing project needs
  the content, not just the inventory's list of names: "extend this" and "replace this" are different
  briefs and the names alone do not separate them.
- **Developer does not get `estimate_cost`.** Cost is not its decision, and Infracost hit the 180-second
  timeout in seven of eight invocations on 7 December. The slow tool belongs to the agent that runs
  once after generation, not to the one inside the repair loop.
- **Security gets `resource_schema`** because its standing rule is to prefer an attribute fix and never
  propose a new resource type to silence a check. Without a schema lookup it is guessing which of the
  two a finding needs.
- **Security gets `read_project_file`, and separately has to start reading the artifact it is already
  handed.** This is A1 in a third place. `RepairLoop.cs:188` passes
  `new Artifact(outputDirectory, state.Files)` — the generated files, with content — and
  `SecurityReviewerAgent.cs:22` reads only `context.GateResults` and discards the rest. Backlog C3
  describes the reviewer as working "with no file content", which read like the host withholding it;
  the host supplies it and the agent ignores it. Two fixes, not one: read the artifact (no tool
  needed, and it is what makes the attribute-versus-resource rule answerable at all), and grant the
  tool for the *pre-existing* files, which are not in `state.Files` and which often decide whether a
  finding matters — a bucket with no access block is a different problem when an
  `aws_s3_bucket_policy` sits beside it in someone's `storage.tf`.
- **Security is the only agent given Trivy.** It is advisory and cannot write; its one lever is
  `RequestsRevision`. So Trivy reaches the developer only as the reviewer's prose, filtered through a
  prompt that states Trivy's known miscalibration — the access-block family reporting one missing
  resource as four HIGH findings, and the CMK checks demanding what `baseline` leaves advisory. This
  **degrades the held-out signal rather than preserving it**, so the section 10 decision still has to
  be made; it degrades it less than a raw feed to the writer would.

`solo` gets the developer column, so the tools dimension stays comparable across profiles.

### Three host-side requirements

Not prompt rules. R4 applies: a limit the model can ignore is not a limit.

1. **No tool takes a free path or a shell string.** The host implements every tool and supplies the
   workspace itself. `read_project_file` validates its argument against the frozen snapshot's file
   list, so the model cannot name a file outside the project. R2 holds: the agent still never touches
   the filesystem, it asks the host to.
2. **Call caps per iteration, counted into the budget.** Indicative: `validate` 3,
   `resource_schema` 10, `scan_security` 2, `read_project_file` 5, `estimate_cost` 1 per *run*. Plus a
   wall-clock ceiling, because an agent free to loop on a 180-second tool will spend the run on it.
   Tool calls count towards `LoopPolicy.MaxTotalTokens` rather than being billed outside it.
3. **Record whether tool calling actually worked.** Support varies by model on OpenRouter, and the
   suite sweeps models. A model with weak function calling would silently use no tools and the row
   would read as a worse architecture rather than a missing capability. Needs a `doctor` check and a
   per-run flag in `run.json`.
4. **`tools: off` must be byte-identical to the behaviour before this step.** It is the control arm,
   and it is only a control if nothing about it changed. So the tool preamble cannot live in the
   shared system prompt: a `Developer.md` carrying "you may call `validate()`" ships that instruction
   to the off arm too, where the model cannot act on it, and the arm stops being the old world. The
   preamble is appended only when the arm enables tools, which makes a prompt depend on the arm for
   the first time and therefore has to be deliberate rather than incidental.

### Why this may be the better experiment

`tools: [off, on]` is one variable in the same suite, measured by columns that already exist:
`iterations` should fall toward 1, `inputTokens` should fall as whole-file resends stop, `tCliMs`
should rise as local tool runs replace them, and `e` carries the trade-off in one number.

The between-profile spread on `sQuality` was 0.90 against within-profile noise reaching 2.70 — too
small to see. A change that collapses median iterations from three to one is not a 0.90 effect. It is
worth stating plainly that this may be the strongest result available here, and that it is one
variable rather than three confounded ones.

---

## 7B. What the suite compares

*Decided 9 December. This replaces the profile comparison as the headline experiment.*

`solo`, `trio` and `full` differ in how many agents they have and in nothing else: all three run
inside the same gates, the same repair loop, the same ownership rules. So the comparison measured
agent count while holding constant the thing this project is actually about — how much machinery
wraps the model. And every number in `results.csv` so far came from a gated run, which means the
claim "the gates help" has never been measured at all. It is also the first thing a reader will ask
for.

Four arms, each adding one layer to the one before:

| Arm | Agents | Gates and repair | Tools | What it isolates |
|---|---|---|---|---|
| `solo` | 1 | – | – | what a good prompt alone achieves |
| `trio` | 3 | – | – | what coordination adds with no safety net |
| `full-notools` | 5 | yes | – | what the gates and the repair loop add |
| `full` | 5 | yes | yes | what self-checking adds on top |

### Scoring stays identical across arms

Every arm is measured the same way: validate, Checkov, Trivy and Infracost all run, in every arm,
after the run. The only difference is whether the run **acted** on what they said. This is what
`analyse` already does — run the checkers for what they report, not for what they decide — so `V`,
`sArch`, `sTrivy` and `sPerf` stay comparable across the table.

### This does not break R3

R3 says the gates decide. An ungated arm looks like a violation and is not: **no model decides
acceptance there either.** Nothing does. The gates are not overruled by an agent's judgement; they
are explicitly not used as an acceptance test, on the operator's instruction, and the run emits
whatever it produced. That is a different act from letting a model approve its own work, which is the
thing R3 exists to forbid and which remains forbidden in every arm.

### The baseline has to be strong

A weak prompt in the `solo` arm would rig the result and prove nothing. It gets the best single
prompt available, which is `Solo.md` unchanged — the security rules, the provider pin, the archive
rule, all of it. The arm is a fair opponent or it is worthless.

One consequence: the ungated arms get one shot, so `iterations` is always 1 and the repair-churn
columns are constant. That is the point. It isolates one good prompt from iterating against a
checker.

### What this is expected to show, written down before it runs

The ungated arms should fail validate often. On 4 December a prompt rule produced invalid HCL in
every profile and nothing but the gate noticed; an ungated arm would have shipped it. So `V` should
fall, `sQuality` with it, and the gated arms should win decisively on pass rate. The finding would be
that the scaffolding is what makes this reliable, rather than the agent count — which is what the
evidence has suggested all along without ever being measurable.

The uncertain cell is `e`, quality per dollar. The `solo` arm is one model call; `full` with tools
reached 91,294 input tokens on a two-resource change. If the bare arm's quality is not much worse it
may win on efficiency, and that would be a real result worth publishing rather than one to explain
away.

### Naming

The arm labels reuse profile names that currently mean something gated, so `profile`, `ungated` and
`tools` are separate columns in `results.csv` rather than one derived label. A write-up can name the
arms; the data should not have to be decoded.

---

## 8. The usage profile

*Step 7 — not in the spine, but the first thing after it.*

One artifact doing three jobs, and the reason FinOps can stop guessing.

The orchestrator proposes `context/usage.json` — requests per month, storage, data transfer, keyed
by resource type. It always defaults rather than demanding numbers, writes the file, and the cost
comes back with the result; the user edits the file if the assumption was wrong. "What does this cost
at my load" is the question people actually have, and $16.66 with a visible assumption is a better
starting point than a form to fill in.

**Ask about load qualitatively, never numerically** (decided 8 December). "How many requests per
month?" is a question almost nobody can answer before seeing anything. "Roughly how busy is this —
an internal tool, a small site, or something at scale?" is one anybody can answer, and it is allowed
as an up-front question. The host maps the answer to a tier:

| Answer | Requests/month | Storage |
|---|---|---|
| internal / prototype | 10 K | 1 GB |
| small site | 1 M | 50 GB |
| busy | 50 M | 500 GB |

The tier lands in `usage.json` as concrete numbers with the answer that produced them recorded
beside it, so the figure is always traceable to a sentence the user actually said. Auto mode takes
the middle tier and records the assumption.

The host generates `infracost-usage.yml` per run from the inventory (resource addresses are chosen
by the model, so the file cannot be static — backlog E1) and an `infracost.yml` naming it, which is
the form verified to work against Infracost 2.21.0: the upload-inbox design went from `$0` to
`$16.66` a month once the usage file was wired. FinOps then receives real per-resource figures via
`AgentContext.Cost`.

Safety rule carried over from E1: a usage-metered resource type with no entry in the load table
produces **no cost figure at all** for that run, plus a record of what was missing. An absent number
beats one that silently under-counts.

---

## 9. Order of work

Scoped on 8 December: **the six steps below are built and tested first**, and nothing else starts
until they work. The rest follows in the order given after them. Scope is the main risk to the word
"reliable" — half-finished capabilities are what make a tool feel unreliable — and these six are the
minimum that delivers analyse, edit and generate.

Each step is independently shippable and leaves the tool working.

### The spine

1. **Contracts and `.iacagent/`** — sections 1, 2 and 3, plus backlog A1. New
   `Pipeline/ContextStore.cs`. Nothing behaves differently yet except that every agent finally sees
   the prompt and knows the mode. **Done 9 December**, with two deliberate deviations:
   - Section 3, the mode line, landed here rather than as a step of its own. It is one shared helper
     (`Plugins.Agents/TaskText.cs`) and the same edit that fixes A1 touches every call site anyway.
   - `runs/<runId>/` is **not** yet under `.iacagent/`. A run still publishes `run.json`,
     `escalation.md`, `review.md` and the `.tf` files straight into `--out`, because
     `BenchmarkCommand` reads them from there and moving them would break the harness in the same
     change that alters the agents. Step 1 writes `context/` only; the run archive moves later, on
     its own, where the breakage is visible.
2. **`init` and the inventory** — section 6: move the HCL reader out of `Recording/`, add `data`,
   `output`, `variable` and `terraform` block support, build `ExistingConfiguration`, write
   `project.json`. Both analyse and edit depend on this. **Done 9 December**, with one deviation:
   - The auto-init path in `generate` moved to step 3. Enabling brownfield generate before the
     protections exist would advertise a capability that loses data: a run publishes through
     `RunWorkspace.Publish`, which copies the new files over the old, so a model writing `main.tf`
     silently overwrites a hand-written `main.tf`. Reading the directory and protecting it belong
     in the same change.
3. **The ownership model** — section 6: the frozen pre-existing snapshot, the three categories,
   blocking issues scoped to owned files, merge instead of replace, backend overridden to local,
   and the auto-init path in `generate` with its confirmation. This is what makes editing safe.
4. **`analyse`** — section 6: a profile with no developer. Nearly free once 1 and 2 exist, and the
   only capability here that cannot go wrong.
5. **Orchestrator review between iterations** — section 4, with the host-side triggers and caps.
   The multi-agent claim lives or dies here: it is the first mechanism a profile with an orchestrator
   has that `solo` structurally cannot have.
5a. **The checkers as tools** — section 7A. Start with `validate()` and `resource_schema()`: between
   them they close both observed systematic failures, and they are the two cheapest to build.

   **Build order against step 5 does not matter, because `tools` is a suite dimension.** An earlier
   draft of this plan argued it did: step 5 fires on gate failures, tools suppress gate failures by
   design, so adding tools first would install the re-planner where nothing triggers it. That holds
   only for a single arm. With `tools: ["off","on"]` the off arm *is* the failure-rich world,
   permanently rather than historically, so the re-planner stays measurable either way. Order on
   product value instead.
6. **Destroy detection** — promoted into the spine because without it "supports existing
   infrastructure" cannot be said honestly. **Done 9 December**, and not as scoped here. Decision 16
   said local state only and no credentials; the first half of that turned out to be impossible and
   the second half turned out to be free.

   A plain `terraform plan` cannot run offline with the AWS provider at all: it calls
   `STS GetCallerIdentity` while configuring itself, failing on an IMDS timeout with no credentials
   and on `InvalidClientTokenId` with dummy ones. A state-versus-configuration diff was nearly
   accepted instead. What rescued it was a Terraform **override file** — the provider's `skip_*`
   arguments live on the user's provider block, which a run does not own, but an override merges into
   whatever block is there. A plan then completes in about two seconds with no credentials, no
   network and no environment variable.

   The diff was kept as the fallback and is the weaker answer: an end-to-end run asked for a queue to
   be replaced, the model changed an immutable attribute, and the resource stayed declared — so the
   diff reported nothing removed while the plan reported `replace`. Replacement detection is
   available from the plan and from nothing else, the published provider schema included.

   Still blocking rather than asking: in auto mode a request that legitimately wants a resource
   replaced cannot complete. Routing that through the interactive review is the next piece.

### Where the spine actually left things, 9 December

The six steps are done, with tools (5a) built early. `generate --fix` landed with step 4, and two
backlog items were closed on the way because the work ran through them: **E2**, the repair-churn
columns, and **D1**, the gate-name literals.

Two things are not done and are worth naming separately from the list below, because neither is a
feature:

1. **The suite has not been run once against any of this.** Section 10 says to re-run after step 1
   and keep both pictures. The old baseline was preserved; no new one exists. A1, the ownership
   rules, the review and the tools are all unmeasured, and the handful of single runs used to verify
   them are anecdotes.
2. **Most of the spine is invisible to the suite as it stands.** Every task starts from an empty
   directory, so steps 2, 3, 4 and 6 cannot be seen by the harness at all. Brownfield suite tasks
   stopped being optional at step 2.

Also carried over, each small on its own: only the developer has a toolbox, so the per-role grants in
section 7A are unwired; the scope rules in R5 are decided and implemented nowhere, so nothing yet
declines a request for a React dashboard; and `tools: ["off","on"]`, the `doctor` check for function
calling, and the held-out-scanner decision in section 10 are all still open.

### Afterwards: eleven items, in this order

Reordered on 9 December, after the smoke run, to fold in the items that were being carried outside
the list. The order is by dependency first and by what unblocks interpretation second, not by
appetite. Items 5 and 6 are independent of 1 to 4 and can move if something else is blocking.

**The instrument, before anything it would measure**

1. **Harder tasks.** Three of four arms tied at 96.7 on `hello-lambda`, and `sIntent` sat at its
   ceiling on `upload-inbox` in December. Measured twice now: the current tasks cannot separate the
   arms, so any change made before this is scored on a blunt instrument and any number read from it
   is an argument about noise.
2. **Brownfield suite tasks.** Every task starts from an empty directory, so `init`, the ownership
   rules, `analyse` and destroy detection — four of the six spine steps — are invisible to the
   harness by construction. A task that begins with existing `.tf` files, and asserts the
   pre-existing resources survive, makes them scoreable.
3. **Decide the held-out scanner** (section 10). Costs nothing: it is a decision, not work. It has
   to be made before item 10 spends it, and deciding after the fact means rerunning everything that
   depended on the answer.

**Cheap, decided, and currently wrong**

4. **The prompt leftovers.** **R5** first: the scope rules are decided and implemented nowhere, so
   the tool will presently attempt a React dashboard. Then backlog C2, a provider-version floor,
   which removes the failure class that broke solo on 6 December. Then C4, the JSON-repair retry
   that echoes an entire malformed reply back to the model.
5. **Usage profile** — section 8. `monthlyFixedUsd` read `0` for every passing arm in the smoke run,
   so a whole scored axis contributes nothing. The only item on this list with a measurement already
   proving it is needed.
6. **A `doctor` check for function calling.** Hazard 3's other half. Tool calling is confirmed on
   `openai/gpt-4.1-mini` and unknown everywhere else, and a model that quietly ignores its tools
   reads as a worse architecture. Cheap insurance before any sweep over models.

**Dependent work**

7. **Advisors after the gates** — section 7, with roll-back-to-last-good built first. Also the
   prerequisite for FinOps' `estimate_cost` rather than a companion to it: while FinOps is an
   Advisor it runs before any Terraform exists, so there is nothing to price and the grant is inert.
8. **Per-role tool grants** — the section 7A matrix. Only the developer has a toolbox today. Waits
   on 3, because the security reviewer's grant includes Trivy, and on 7, because FinOps' grant is
   inert until it runs post-write.
9. **Orchestrator as dispatcher** — section 5, briefs. Deliberately after step 5 of the spine: that
   was a re-planner on today's requirements schema and this changes the schema. Also deliberately
   after 1 and 2, because it is the change most likely to move numbers invisibly.
10. **Trivy as an advisory scanner**, then the curated blocking list (backlog B4). Waits on 3.
11. **`runs/<runId>/` under `.iacagent/`.** Housekeeping, deferred from step 1 because
    `BenchmarkCommand` reads `run.json` from `--out` and moving it would have broken the harness
    inside a change that altered the agents. Last because nothing depends on it.

Done on `feat/agent-plan-eleven`, in this order, each with a test:

1. `benchmarks/separating-suite.json`. A hello API scores 0. Two incomplete order desks score differently.
2. A task `seed` is written before the run. Dropping the pre-existing bucket fails its check.
3. Held-out scanner: Trivy stays off the developer. Suites opt in with `scanners: ["checkov", "checkov+trivy"]`. The default is checkov only, so existing suites do not show Trivy to anyone.
4. An out-of-scope request stops the run with one sentence. The provider pin is 5.0.0 or newer. A bad developer reply is not sent back on the format retry.
5. A usage file is written at the small tier unless requirements say `internal` or `busy`. A metered type with no row leaves the monthly figure empty.
6. `doctor` reports function calling, and `run.json` records `models.functionCalling`.
7. Reviewers run after a pass. One revision is allowed. A revision that fails a gate is discarded. FinOps is a reviewer.
8. Tool grants follow the role matrix. The developer does not get `estimate_cost`.
9. The orchestrator may return `briefs`. Each agent still sees the user's prompt.
10. Trivy findings shown to the security reviewer are advisory. The access-block family collapses to one issue. Nothing in that list blocks.
11. The run is copied to `.iacagent/runs/<runId>/`. `run.json` remains at the output root.

Still out of scope: E-c, adopting live AWS resources that are not under Terraform.

`AGENTS.md` section 2A keeps files near 300 lines. `PipelineRunner.cs` is already at 300, and step 4
puts the orchestrator inside `RepairLoop` (285 lines), so steps 3, 4 and 7 extract rather than
extend: `OrchestratorReview.cs`, `AdvisoryStage.cs`, `ExistingConfiguration.cs`, `ContextStore.cs`.

---

## 10. What this does to the benchmark

Recorded here so it is a decision rather than a surprise.

- **Step 1 (A1) changes what trio and full produce.** The nine-run baseline on `main` is the before
  picture, and it is on the old formula set, so save `results.csv` from it somewhere outside `out/`
  before starting — once step 1 lands those numbers are unreproducible.
- **Step 5 adds up to one `Strong` call per repair iteration**, so the profiles that have an
  orchestrator get more expensive exactly when a run goes badly. Steps 8 and 9 add more. `full` gets
  more expensive overall, so the claim it has to support is "better per dollar" — which is what the
  `e` column already measures.
- **Step 5 is also the first change that should move the repair-churn numbers, and `results.csv`
  cannot see them.** It records only the last iteration's issue counts, so the 7 December
  2 → 6 → 2 → 0 progression is invisible. Backlog E2 — a first-attempt and a maximum blocking count,
  both derivable from `document.Iterations` with no schema change — stops being optional at step 5.
  It is the only column that would show a re-planner working.
- **Step 11 gives the agents Trivy**, at which point `sTrivy` stops being a held-out signal and
  becomes a fix-rate. Either accept that and lean on `sIntent`, parsimony and cost as the independent
  axes, or add `scanners: ["checkov", "checkov+trivy"]` as a suite dimension so the held-out arm
  survives (backlog B4). Decide before step 11, not after. It is late in the order, so there is time.
- **Steps 2, 3, 4 and 6 are invisible to the current suite entirely**, because every benchmark task
  starts from an empty directory. Brownfield and analyse capabilities need suite tasks that begin
  with existing `.tf` files before the table can say anything about them at all.
- **Step 5a adds `tools: [off, on]` as a suite dimension**, in the same shape as
  `security: ["baseline","strict"]` — one field on the suite record beside `Security`
  (`BenchmarkSuite.cs:16`), one reader, one loop level, one column. It doubles the run count rather
  than confounding anything, which is the opposite of how the profile comparison behaves.
  3 × 2 × 3 repeats is 18 runs.
- **The interesting cell is the interaction, not either main effect.** If `tools: on` flattens
  `solo`, `trio` and `full` towards each other, the claim is that tools substitute for coordination —
  sharper, and more useful to a reader, than "tools help" or "coordination helps" on their own.
- None of it is measurable on `hello-suite`: between-profile spread on `sQuality` was 0.90 against
  within-profile noise up to 2.70, and `sIntent` is at its ceiling. Harder tasks — and brownfield
  tasks, which this plan makes possible — are a prerequisite for the table to referee any of this.

---

## 11. Decisions taken

Settled 8 December. Each is one rule in one place, so any of them can be revisited cheaply.

**Scope** (R5)

1. Partly out of scope: build the infrastructure, write the handler, state which part is not what the
   tool is for.
2. Handler code: attempt it, but declare up front that application logic is not the tool's purpose
   and that no gate checks it. Smallest version the request allows.
3. Fully out of scope: one sentence that also names what the tool does, then stop. No counter-offer.

**Existing infrastructure** — the standing instruction is to be extremely careful with anything the
run did not create.

4. A change that requires editing inside a `module`: stop and say so. Never edit module internals.
5. Existing provider pin conflicts with what the request needs: stop and ask. A provider bump
   affects every resource in the project, which is too large a side effect to take silently.
6. Deleting or replacing an existing resource: never without asking, every time, no exceptions for
   an "obvious" case.
7. Several root modules under the target path: ask which one.

**Interaction**

8. Mid-generation questions are allowed but rare, and degrade to a recorded assumption when nobody
   is at the terminal.
9. Load is asked qualitatively, never as a number, and mapped to a tier (section 8).

**Files**

10. `.iacagent/` is the folder name. Whether any of it goes into git is the user's choice, not the
    tool's: the directory exists for the tool to work, the tool writes no `.gitignore` of its own,
    and `README.md` documents what each part is so the user can decide. `context/` is the part worth
    committing if they want a record of why the infrastructure looks the way it does.

**Entry points and scope**

11. `full` first. `trio` and `solo` keep today's behaviour until `full` works properly; whether the
    section 4 review is later extended to `trio` is a separate decision, taken when there is
    something working to extend.
12. `generate` auto-inits when it finds `.tf` files and no `.iacagent/`, rather than erroring with
    "run init first". An error teaches people to type `init` without reading what it found; a
    confirmation prompt makes them look.
13. `analyse` is a real command backed by a developer-less profile, not an intent the orchestrator
    infers. Inference remains a convenience that can suggest it, never a guarantee that replaces it.
14. Ownership is a snapshot frozen at run start, not a question about what is on disk. This is what
    keeps a greenfield run from asking permission to edit the file it wrote one iteration ago.
15. Acting on an analysis is a handoff, not a merged command: `analyse` persists findings with ids,
    `generate --fix <id>` acts on one. A finding reaches the orchestrator as a *request* ("the
    uploads bucket allows public ACLs"), never as a patch, so the plan-implement-gate path is never
    bypassed. Selecting a finding is what names its resource, promoting it from ownership category 3
    to category 2.
16. Destroy detection reads local state files only — `terraform plan -refresh=false` against an
    existing `terraform.tfstate`. No AWS credentials in the spine; reading the live account stays
    behind an explicit flag, later.
17. Six-step spine first (section 9), everything else after.

**Tools** (section 7A, decided 9 December)

18. The checkers are offered to agents as tools **and** kept as gates. Tools answer questions and
    decide nothing; the gates decide acceptance and stay fixed. Replacing the gates with strict rules
    in agent personas was considered and rejected: on 4 December a prompt rule was itself the cause of
    a failure in every profile, and on 6 December a prompt rule was *obeyed* and the output still
    failed, so a persona cannot be the acceptance test.
19. Tool grants are static per role, declared in the profile. The orchestrator decides what to ask an
    agent for, not what that agent is capable of — a routing mistake by a model is silent, and for the
    experiment the capability set has to be constant across runs.
20. `plan()` is host-run on a schedule, not an agent tool: an agent must not decide when safety gets
    checked.
21. Trivy goes to the security reviewer only, never to the developer. It is the weakest leak of the
    held-out scanner, not the absence of one.

### Still open

- Held-out scanner, decided: Trivy is never given to the developer. The security reviewer sees it
  only when the suite lists `checkov+trivy`. The curated blocking list stays empty, so the repair
  loop does not spend the signal. Scoring still runs Trivy for every arm.
- For E-b, whether variable and output awareness is enough in pass one. `HclReader` already covers
  `resource`, `module`, `provider`, `locals` and `variable`; `data`, `output` and `terraform`
  (backend, `required_providers`) are missing and are the concrete brownfield work.
