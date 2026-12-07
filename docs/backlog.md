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

### B4. Give the agents Trivy findings, as a curated gate and a measured condition

Today the agents see Checkov only. Trivy runs post-hoc in `Benchmark/MisconfigScanner.cs` for
scoring and never reaches an agent. The idea of feeding it in is sound in principle — Checkov's free
tier leaves severity empty, so `CheckovSeverityCatalog` defaults 29 of 35 findings to `Low` — but the
7 December Trivy output shows the raw feed would do harm, and shows why:

```
HIGH  AWS-0086  S3 Access block should block public ACL        aws_s3_bucket.upload_manifests
HIGH  AWS-0087  S3 Access block should block public policy     aws_s3_bucket.upload_manifests
HIGH  AWS-0091  S3 Access Block should Ignore Public ACL       aws_s3_bucket.upload_manifests
HIGH  AWS-0093  S3 Access block should restrict public bucket  aws_s3_bucket.upload_manifests
HIGH  AWS-0096  Unencrypted SQS queue                          aws_sqs_queue.uploads
HIGH  AWS-0132  S3 encryption should use Customer Managed Keys  aws_s3_bucket.upload_manifests
```

Three problems, in order of importance:

1. **Four of the six HIGH findings are one missing resource.** AWS-0086, 0087, 0091 and 0093 are
   facets of a single fix, which the LOW finding AWS-0094 states outright: each bucket should define
   an `aws_s3_bucket_public_access_block`. The dedupe key in `MisconfigFindings.TrivySeverities` is
   `ID + resource`, so one absent four-line resource scores 4 × 0.25 = 1.00 and floors `sTrivy` by
   itself. `sTrivy = 0` has never been evidence that a configuration is insecure.
2. **Two of the six demand what the security policy excludes.** AWS-0132 wants a customer-managed KMS
   key, and `AGENTS.md` section 1 lists KMS CMK among the checks that stay advisory under `baseline`
   because they can only be fixed by adding infrastructure. AWS-0096 may be satisfiable with the
   `sqs_managed_sse_enabled` attribute or may require a KMS key; that has to be verified against the
   installed Trivy before either answer is trusted. Sending these to the developer would instruct the
   models to add a KMS key, which the same project calls over-engineering and which a parsimony
   metric would then penalise — the log-group trap in A2, one layer deeper.
3. **Trivy is currently the only held-out scanner.** Checkov is inside the repair loop, so the agents
   fix what it shows them and it passes with zero blocking issues. Trivy is outside the loop and
   still finds things. That asymmetry measures whether gate-driven repair generalises or only
   satisfies the checker it was shown, which is a finding in its own right about this architecture.
   Putting Trivy in the loop spends it, so it should be spent deliberately.

So the conclusion is not that Trivy is more reliable than Checkov. The two are miscalibrated in
opposite directions: Checkov under-grades because severity is absent, Trivy over-counts because one
fix appears as four rules and it demands customer-managed keys.

What to do, when measurement is trustworthy:

- Curate a Trivy blocking list the way `CheckovOptions.BlockingChecks` was curated. On this evidence
  it would be short: the access-block family is one free resource closing a real public-exposure
  hole, which is worth blocking on even though it adds a resource, because that exclusion rule was
  written for VPCs and NAT gateways rather than a no-cost guard. Leave the CMK checks advisory.
  `AGENTS.md` hard rule 9 applies — verify every AVD ID against the installed Trivy.
- Dedupe by fix rather than by rule id, at least collapsing the access-block family. Deferred rather
  than done now because deciding which rules are facets of one fix is a curation judgement; until it
  exists, `results.csv` reports raw per-severity counts and the documentation states that they are
  rule instances.
- Add it as a suite dimension, `scanners: ["checkov", "checkov+trivy"]`, in the same shape as
  `security: ["baseline","strict"]`, so the held-out arm survives and the effect of the second
  scanner becomes a result instead of a changed constant.

Architecturally this costs nothing in Host or Core: a `TrivyGate : IGate` plus `TrivyOptions` in
`Plugins.Gates` and one registration line in `Cli`, which is extension point 2 working as designed.
Advisory findings already reach the security reviewer, so `review.md` would carry the second
perspective before anything blocks.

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
