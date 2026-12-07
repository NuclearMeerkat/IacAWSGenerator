# Backlog

Findings that are real but deliberately deferred. Recorded 7 December 2026, after the first
upload-inbox run in which every profile passed the gates.

The order here is not the order to do them in. The decision taken on 7 December was to make the
benchmark trustworthy first, so that any later change to the agents can be measured instead of
guessed at. Nothing in this file should be started before the measurement work is finished.

Each item names the file so the claim can be checked rather than taken on trust.

---

## A. Validity of the comparison between profiles

### A1. The developer never sees the user's prompt in trio or full

`TerraformReply.UserMessage` sends `context.RequirementsJson ?? context.Prompt` — one or the other,
never both. `SoloDeveloperAgent` and `DeveloperAgent` call the same method, so:

- `solo` has no orchestrator, `requirements` is null, and the developer reads the **full prompt**.
- `trio` and `full` have an orchestrator, so the developer reads **only the requirements JSON** and
  never the user's words.

The schema in `Prompts/Orchestrator.md` is `{"summary","region","resources[]"}`. The upload-inbox
prompt carries three exact routes, `page` and `limit` defaulting to 20, four field names, three
resource names and three prohibitions. Any of that not captured by a summary string and a list of
resource names is gone before the developer starts.

This handicaps trio and full relative to solo by construction, so the current numbers partly measure
how much the orchestrator loses rather than whether more agents help. Sending both the prompt and the
requirements JSON is a one-line change in `TerraformReply.UserMessage`.

**Must be fixed before any profile comparison is published.** It is listed here only because it
changes what the models produce, and therefore has to land either side of a measurement baseline, not
in the middle of one.

### A2. The developer prompts instruct the over-engineering the benchmark counts as a defect

`Prompts/Developer.md` and `Prompts/Solo.md` both say: "A hello API is an HTTP API, one Lambda, its
log group, and a small IAM role." That sentence is a leftover from the hello-lambda task and tells the
model to add a CloudWatch log group. In the 7 December run trio and full each wrote two
`aws_cloudwatch_log_group` resources that the prompt never asked for.

`AGENTS.md` section 1 defines "better" as including "does not over-engineer (no resources the prompt
did not ask for)". A parsimony metric cannot be valid while the prompt manufactures the behaviour it
scores, so **this must be removed in the same change that adds any resource-count term** (see the
measurement work), not later.

### A3. The security reviewer cannot affect the artifact

`RepairLoop.RunReviewerAsync` is reached only on `NextStep.Succeed` — after the gates have already
passed. It receives non-blocking issues only and writes `review.md`. It cannot change the Terraform,
so for trio and full it is tokens and wall-clock with no possible effect on quality, which penalises
those profiles on `sPerf` and cost for output that nothing consumes.

Decide one of: give it a pre-gate role, or drop it from the profiles and stop paying for it. Either
way the choice has to be stated in the thesis, because "trio" currently means "solo plus a
requirements step plus a document nobody reads".

### A4. No agent except the developer ever sees a gate result

`AdviceAgent` (architect, FinOps) runs once, before any Terraform exists, and returns a short
paragraph. On a repair the design notes persist but the advisors are never called again. So when
validate fails three times on the same error, no agent is in a position to propose a different shape.

In the 7 December run full oscillated 2 → 6 → 2 → 0 blocking issues across four iterations with no
help available to it.

---

## B. Things the system could do and does not

### B1. A critic that runs before the gates

The only reviewer of generated Terraform today is deterministic. A model that reads the configuration
before `terraform validate` and can send it back once would have caught both observed systematic
failures: the hash of a zip the configuration never creates (4 December, all profiles), and `tags` on
`aws_api_gateway_deployment` under a pinned provider 4.x (6 December, solo).

This does not conflict with the hard rule that gates decide. A critic can only request a revision; it
can never approve. Worth a plan step of its own once measurement is trustworthy, because it is the
first change that would plausibly make a multi-agent profile genuinely better rather than merely
more expensive.

### B2. Give the FinOps agent real cost data

`Prompts/FinOps.md` asks a model to explain monthly cost while being shown no cost data, so it
guesses. The Infracost breakdown already exists in the run. Once the monthly figure is recorded
(measurement work), feeding the breakdown to this agent is the one change that would make it useful.

### B3. Ask for more than one Terraform file

`AGENTS.md` section 7 says a repair sends only the failing files, and `RepairContext.FailingFiles`
implements it — but every model writes a single `main.tf`, so "only the failing files" is always the
whole configuration. Full's four repairs consumed 14,449 input tokens for this reason. A prompt rule
asking for `main.tf`, `iam.tf`, `api.tf` would make the existing context design do what it was
written to do.

---

## C. Smaller prompt defects

- **C1.** `Prompts/Orchestrator.md` hard-codes `"region":"eu-central-1"` in its output example while
  the task asks for eu-west-1. It did not bite in the 7 December run, but an example value that
  contradicts the task is a trap. Use a placeholder.
- **C2.** No provider-version floor anywhere. Models pin `~> 4.0` and `4.54.0`, which is what broke
  solo on 6 December. A rule naming a modern baseline removes that failure class and leaks no task
  answers.
- **C3.** `Prompts/SecurityReviewer.md` is three lines, is handed 31 to 35 findings with no file
  content, and is asked to summarise each in several sentences. Long, expensive, unread.
- **C4.** The JSON-repair retry in `TerraformReply.WriteAsync` echoes the entire malformed reply back
  to the model. On a 14k-token bad output that second call is expensive.

---

## D. Housekeeping

- **D1.** Gate-name literals live in five places — `RepairLoop`, `FunctionalScore`,
  `PerformanceScore`, `PlanReviewer`, and each gate's own `Name`. `Core/KnownGates.cs` holds only the
  synthetic names (orchestrator, developer). Renaming a gate today means five edits.
- **D2.** `Recording/HclCursor.cs` is 301 lines against the roughly 300-line guideline in
  `AGENTS.md` section 2A.
- **D3.** `BenchmarkCommand.ScanAsync` runs Checkov and Trivy on a combination that failed before
  `run.json` existed, although every score column for that row is empty regardless.
- **D4.** Resume never retries a timed-out or errored run, because the only key is whether `run.json`
  exists. Redoing a bad run means deleting folders by hand. A `--redo-failed` flag, or treating
  `Cancelled` and `Error` as not-done, would close it.

---

## E. Infrastructure

### E1. Self-host the Infracost pricing API

The Infracost CLI is Apache-2.0 and the Cloud Pricing API is Apache-2.0 and self-hostable, so there
is no licensing reason to replace it, and Terracost (the main open-source alternative) has narrower
resource coverage. The reason to self-host is methodological: upstream prices refresh weekly, so a
monthly-cost figure recorded in December is not comparable with one recorded in February. A
self-hosted instance pins the price snapshot and makes the figure reproducible, and it also removes
the 1,000-call-per-month cap on the hosted free tier before any large suite runs.

Point `INFRACOST_PRICING_API_ENDPOINT` at a local container. Record the snapshot date in
`run.json` so the prices behind a number are identifiable.
