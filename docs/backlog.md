# Backlog

Findings that are real but deliberately deferred. First recorded 7 December 2026; cleaned on
9 December, when everything that had been done was removed. The decisions behind the removed items
are in `docs/agent-plan.md` and `docs/observations.md`, and the history is in git.

The order here is not the order to do them in. Make the measurement trustworthy first, so that any
change to the agents can be measured instead of guessed at.

Each item names the file so the claim can be checked rather than taken on trust.

---

## B. Things the system could do and does not

### B1. A critic that runs before the gates

Reviewers can now ask for one revision (`Pipeline/PostGateReview.cs`), but only after every gate has
passed, so they cannot help a configuration that does not validate. A model that reads the
configuration before `terraform validate` and can send it back once would have caught both observed
systematic failures: the hash of a zip the configuration never creates (4 December, all profiles), and
`tags` on `aws_api_gateway_deployment` under a pinned provider 4.x (6 December, solo).

This does not conflict with the rule that gates decide. A critic can only request a revision; it can
never approve. It is the change most likely to make a multi-agent profile better rather than merely
more expensive, so it should land between two measurements, not before the first.

### B3. Ask for more than one Terraform file

`AGENTS.md` section 7 says a repair sends only the failing files, and `RepairContext.FailingFiles`
implements it. But `Prompts/Developer.md` shows a single `main.tf` as its output example, and every
model writes one file, so "only the failing files" is always the whole configuration. Full's four
repairs on 7 December consumed 14,449 input tokens for this reason. A prompt rule asking for
`main.tf`, `iam.tf`, `api.tf` would make the existing context design do what it was written to do.
It changes what the models produce, so it belongs between two measurements.

---

## D. Housekeeping

- **D2.** `Terraform/HclCursor.cs` is 301 lines against the roughly 300-line guideline in `AGENTS.md`
  section 2A.
- **D4.** Resume never retries a timed-out or errored run. `BenchmarkCommand` skips a combination
  when its `run.json` holds the same prompt, and a timed-out run writes one with outcome `Cancelled`.
  Redoing a bad run means deleting folders by hand. A `--redo-failed` flag, or treating `Cancelled`
  and `Error` as not done, would close it.
- **D5.** Pipeline code depends on the `Benchmark` namespace. `Pipeline/RepairLoop.cs` writes the
  Infracost usage file with `Benchmark/InfracostUsage.cs`, and `Pipeline/PostGateReview.cs` reads
  Trivy output with `Benchmark/TrivyAdvisory.cs`. Both are used by `generate`, not only by the
  benchmark, so they belong in a shared folder, as `HclReader` and the severity catalog were moved
  before. Nothing breaks today; the folder name only misleads a reader about what `generate` needs.
- **D7.** Load pricing knows seven resource types (`InfracostUsage.HasRow`), and the safety net that
  empties `monthlyLoadUsd` for a metered type without a row knows only one more, `aws_kinesis_stream`.
  A NAT gateway's data processing, SNS, EventBridge or CloudFront in a design are metered but on
  neither list, so their usage charges read as $0 with no warning. `benchmarks/pilot-suite.json`
  stays inside the seven types for this reason. Extend both lists before a task invites those types.
- **D6.** `Tools/RoleTools.cs` grants tools by matching agent names as strings
  (`"security-reviewer"`, `"finops-explainer"`). Renaming an agent silently removes its tools,
  with no error and no failing test, and the arm then measures an agent without tools. A constant
  shared with the agent, or a grant keyed by role, would make the rename fail to compile.
