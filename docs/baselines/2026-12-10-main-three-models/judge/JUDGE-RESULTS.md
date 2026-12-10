# LLM-as-a-judge review of the main suite

A blind review of all 108 runs, plus 8 planted-defect controls, by Claude in a separate Claude Code
session on 10 December 2026. Each run was judged by its own sub-agent that saw only the task prompt
and the generated files under an anonymous id; it never saw the model, the arm, `run.json`,
`review.md` or any other run. The prompt and rubric are `../../judge-prompt.md`; the id key is
`../../judge-key.csv`; the controls are `../../judge-planted.csv`.

Files: `judgments/` (one JSON per run, with evidence for every score), `judgments-repeat/` (12
runs judged a second time by new agents), `judgments.csv` (the judge's table), `joined.csv` (every
score next to the run's task, arm, model, gate result, intent and `sArch`).

Rubric, each 1–5: **C1** requirement fidelity · **C2** application (handler) code · **C3** would it
apply and work end to end · **C4** security judgement · **C5** design judgement (extras credited when
they have a clear benefit) · **C6** maintainability. Plus **overall** 1–10 and a **verdict**.

---

## Is the judge trustworthy?

No human expert scored the runs, so the judge was checked three ways.

**1. Planted defects: 8 of 8 found.** Each control is a good run with one known flaw added that
still passes `terraform validate`. The judge named the flaw as a top issue every time.

| Control | Flaw | Target score, source → control | Overall |
|---|---|---|---|
| R109 | unused VPC + NAT gateway | C5 4 → 2 (listed as unjustified extra) | 8 → 5 |
| R113 | unused VPC + NAT gateway | C5 2 → 2 (listed as unjustified extra) | 3 → 3 |
| R110 | no API Gateway invoke permission | C3 3 → 2 | 7 → 5 |
| R114 | no API Gateway invoke permission | C3 2 → 2 | 3 → 3 |
| R111 | stub handler | C2 4 → 1 | 8 → 5 |
| R116 | stub handlers | C2 4 → 1 | 7 → 4 |
| R112 | `dynamodb:*` on `*` | C4 4 → 2 | 3 → 3 |
| R115 | `dynamodb:*` on `*` | C4 4 → 2 | 8 → 6 |

Where the score did not move (R113, R114, R112's overall), the source run was already scored low
for other reasons, and the planted flaw was still named. R114 is a weaker test than the others: the
edit left an empty `# Lambda Permissions for API Gateway` comment, which the judge noticed.

**2. Repeat consistency: high.** On the 12 runs judged twice, the verdict matched 12 of 12, every
criterion was within 1 point in 12 of 12, exact agreement was 9–11 of 12 per criterion, and the mean
difference in overall was 0.17 on the 10-point scale.

**3. Agreement with known facts.** Runs that fail the gates average C3 1.3 against 2.9 for valid
runs, and overall 2.8 against 5.0. Runs that missed an intent check average C1 2.6 against 3.6.

Together: the judge finds real defects, repeats itself, and agrees with the facts we can check. Its
blind spot is style: blinding hides labels, not how a model writes.

---

## Results

### By model and arm (mean scores; verdicts approve-with-changes / reject; no run got a plain approve)

| Model | Arm | C1 | C2 | C3 | C4 | C5 | C6 | Overall | AwC / Reject |
|---|---|---|---|---|---|---|---|---|---|
| gpt-4.1-mini | solo | 2.8 | 1.2 | 1.2 | 3.4 | 2.2 | 2.4 | 2.8 | 0 / 9 |
| | trio | 2.6 | 1.0 | 1.0 | 3.7 | 2.4 | 2.4 | 2.6 | 0 / 9 |
| | full-notools | 3.4 | 1.3 | 1.2 | 3.7 | 2.6 | 2.8 | 3.2 | 1 / 8 |
| | full | 3.4 | 2.1 | 2.0 | 3.3 | 2.7 | 2.9 | 3.9 | 2 / 7 |
| DeepSeek | solo | 3.9 | 2.9 | 3.4 | 3.4 | 3.2 | 3.4 | 5.9 | 8 / 1 |
| | trio | 4.2 | 3.3 | 3.8 | 4.0 | 3.7 | 3.7 | 6.7 | 9 / 0 |
| | full-notools | **4.7** | **3.8** | **4.0** | 4.1 | 3.7 | 3.8 | **7.3** | 9 / 0 |
| | full | 4.2 | 3.0 | 3.4 | 4.2 | 3.6 | 3.7 | 6.4 | 8 / 1 |
| Gemini 3.1 Pro | solo | 3.1 | 1.4 | 2.6 | 3.8 | 2.9 | 3.1 | 3.8 | 2 / 7 |
| | trio | 3.6 | 1.8 | 2.8 | 3.6 | 3.2 | 3.0 | 4.6 | 4 / 5 |
| | full-notools | 3.3 | 1.6 | 2.8 | 3.8 | 3.0 | 3.2 | 4.0 | 2 / 7 |
| | full | 2.6 | 1.0 | 2.2 | 3.6 | 2.4 | 2.8 | 3.3 | 0 / 9 |

### Infrastructure only (mean of C4, C5, C6, leaving out handler code)

| Model | solo | trio | full-notools | full |
|---|---|---|---|---|
| gpt-4.1-mini | 2.70 | 2.85 | 3.00 | 2.96 |
| DeepSeek | 3.37 | 3.78 | 3.85 | 3.81 |
| Gemini | 3.26 | 3.26 | 3.33 | 2.93 |
| All | 3.11 | 3.30 | 3.40 | 3.23 |

### Extra resources

About three per run in every arm (2.9 solo and trio, 3.4 and 3.3 full), and the judge called 88% of
them justified: log groups with retention, tags, `default_tags`, scoped log permissions, outputs.
Only 9–10 per arm, across 27 runs, were judged to have no clear benefit. There is no
over-engineering problem in this data, and the multi-agent arms do not build more needlessly than
solo.

### What the judge raised that the gates cannot

From the `human_only` fields of the 108 real runs: no authentication on the API (78 runs), no input
validation (49), full-table `Scan` instead of a query or pagination (35), cost remarks (35), no
outputs such as the API URL (28), log handling (24), stub handlers (20 called out explicitly),
idempotency (10).

---

## Reading

**1. The judge sees what the numbers miss: stub handlers.** Gemini passed every gate in 36 of 36
runs, yet 27 of them ship a handler that returns `OK` and does nothing (C2 ≤ 1). gpt-4.1-mini did
the same in 10 of its valid runs. DeepSeek wrote real handlers in all but 2 runs. Gate validity,
intent checks and Checkov cannot see this, because the infrastructure around a stub is correct. That
is why Gemini, best on the gates, is rejected in 28 of 36 runs, and DeepSeek, second on the gates,
is the judge's clear first: 34 of 36 approve-with-changes, overall 6.6 against 3.9 and 3.1.

**2. Part of that is our own scope, not only the model.** The orchestrator prompt says the tool
"is not a programming tool" and tells it to keep handler code small and to note that application
logic is not checked; the solo and developer prompts say "You write AWS Terraform". Gemini read
that literally, and more so with more agents: stubs in 6 of 9 solo runs, 9 of 9 full runs. The
tasks, though, describe behaviour ("saves each note"), so a reviewer expects it. Whether handler
code is in scope is a design decision for the thesis: as written, the tool generates infrastructure
and the judge also scores the application.

**3. A low judge score does not mean a bad setup.** Read without C2, the arms are close: the
infrastructure view moves from 3.11 (solo) to 3.40 (full-notools), and Gemini's infrastructure is
about as good as DeepSeek's solo. The arm differences in the overall score come mostly from handler
code, not from the Terraform.

**4. On the infrastructure, the gated multi-agent arms are modestly better, tools are not.**
`full-notools` scores highest on every model; `full` with tools is equal or lower, on Gemini
noticeably (2.93 vs 3.33). This matches the gate results: tools did not buy quality.

**5. Extra resources were not a problem.** About 88% were judged justified, and the count barely
differs by arm. The rubric's choice to credit useful additions mattered: a plain "nothing beyond the
request" rule would have penalised log retention and tags in almost every run.

**6. What a reviewer would still ask for in every arm:** authentication on the API, input
validation, and queries instead of full scans. These are design questions the prompts left open,
and no arm closed them on its own.

## Limits

- One judge model (Claude). A second judge from another family would show how much is judge taste.
- The judge is from a different family than the three generators, but not proven free of bias for
  or against their styles.
- No human calibration; the planted defects, repeats and gate agreement stand in for it.
- Usage limits interrupted the judge session; 19 judges (R068–R086) were resumed rather than
  restarted. Each still saw only its own run.
- R001–R015 got the rubric pasted into their request, the rest read the same text from a file. The
  wording was identical (checked).
