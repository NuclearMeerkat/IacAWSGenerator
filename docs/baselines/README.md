# Baselines

Benchmark runs kept verbatim because the code that produced them no longer exists. `bench/` is in
`.gitignore`, so anything not copied here is one `git clean` away from gone.

Each directory holds the whole run — `results.csv` plus every combination's generated Terraform,
`run.json`, handler source and reports — not just the table. 157 KB buys the ability to check a claim
against the actual configuration a model wrote.

---

## `2026-12-07-upload-inbox/`

> Kept on disk only. Since the main suite this run is no longer tracked in the repository (see `.gitignore`).

Nine runs: three profiles (`solo`, `trio`, `full`) × three repeats of the `upload-inbox` task, all
nine passing the gates. Run 7 December 2026, 22:05–23:21 UTC.

**Code:** `eb6fd08`, *test: run upload-inbox three times per combination*.

**What it is a baseline for.** The measurement work: the 38-column schema, `sQuality` without a time
term, the raised `ArchitectureScore` cap, the per-severity Checkov and Trivy counts, and
`monthlyFixedUsd`. Every formula in `docs/observations.md` was settled against these numbers.

**What it is not a baseline for.** The agent work. Two changes landed after it:

- `2cb5305` cleared the first-task leftovers out of the developer prompts — the sentence that told
  the model to add a CloudWatch log group it was never asked for.
- `95d61da` fixed A1, so `trio` and `full` now read the user's prompt rather than only the
  orchestrator's summary of it.

So this run shows `trio` and `full` working from a summary, under prompts that manufactured one of
the behaviours the suite scores as a defect. Any before-and-after across either change is confounded
by the other.

**What that means in practice.** There is no clean before-picture for A1 on its own; that comparison
was spent. The useful baseline for the agent work is a fresh nine runs at `95d61da`, which is where
forward comparisons should start. Keep this one as the record of how the instrument was calibrated.

**Known reading of these numbers**, from the analysis on 8 December: between-profile spread on
`sQuality` was 0.90 against within-profile noise reaching 2.70, and `sIntent` sat at its ceiling —
so this task cannot separate the profiles, and a harder one is needed before the table can referee
any change to the agents.

---

## `2026-12-09-arms-smoke/`

> Kept on disk only. Since the main suite this run is no longer tracked in the repository (see `.gitignore`).

Four runs on `hello-lambda`, one per arm, on the branch that rebuilt the agents. Run 9 December
2026. **A harness check, not a result:** one run per arm, one task, one model, one temperature.

**Code:** `44597ea`, *test: add a four-arm smoke suite*.

**What it was for.** The first use of the four-arm comparison — one agent with nothing, three agents
with nothing, the full pipeline, the full pipeline without tools — and the first ungated measurement
the project has ever taken. The question was whether an ungated arm produces a complete row, since
its gate verdicts are recorded rather than acted on.

It does. Every column is populated for the ungated arms, Trivy and Checkov included. `solo` emitted
Terraform that validate rejects and therefore has `sFunc` 0, an empty `sQuality` rather than a zero,
and no monthly cost, because invalid HCL cannot be priced.

**Why it is not evidence.** Three of the four arms scored identically at 96.7, so the task could not
separate them — the same ceiling that made the December numbers unreadable. Two things in it are
worth testing properly rather than believing:

- `trio` passed validate first time with no gates at all, at a third of the tokens of the same
  pipeline with gates. If that holds, coordination rather than the gates is what made it work, and
  the gate was a receipt.
- the tools arm took three iterations and 21,716 input tokens against 1,765 for the same arm without
  them, for identical quality. That is the second independent observation of tools costing more than
  they save.

Both are single runs. The real measurement is `upload-inbox-arms.json` at three repeats.

---

## `2026-12-09-pilot-temperatures/`

36 runs of `benchmarks/pilot-suite.json`: three tasks × four arms × temperatures 0.2, 0.6 and 1.0,
one repeat, `openai/gpt-4.1-mini`. Run 9–10 December 2026. The record of the temperature choice:
mid-range did best, so the main suite fixed 0.5. Its `full` arm ran on the tool set before the
3450ba0 redesign, so it is not the tools baseline. Results and reading: `RESULTS.md` in the folder.

---

## `2026-12-10-main-three-models/`

108 runs of `benchmarks/main-suite.json`: three tasks × four arms × three models (gpt-4.1-mini,
DeepSeek V4.1 Flash, Gemini 3.1 Pro) × three repeats at temperature 0.5. Run 10 December 2026, at
84b9095 (Gemini at c98b27f and 9cafb50, which change no pipeline code); every row rescored at
9cafb50. The first full four-arm comparison on the current agent code, and the baseline for the
thesis tables. Results and reading: `RESULTS.md` in the folder.

---

## `judge-key.csv`, `judge-planted.csv` and `judge-prompt.md`

The LLM-as-a-judge review of the main three-model run. Its 108 runs were copied, in an order shuffled with
seed 20261210, to `IacJudge/judge-input/R001…R108` beside the repository. Each copy holds only the
task prompt and the generated files: no `run.json`, `review.md`, `.iacagent/` or path, so the judge
cannot tell model or arm. `judge-key.csv` maps each id back to its run. `judge-prompt.md` is the
exact prompt and rubric given to the judge.

No human expert scored the runs. The judge is checked three ways instead: against facts the gates
already establish (an invalid run must score low on C3), by 12 runs it judges twice, and by eight
planted defects, R109–R116, listed in `judge-planted.csv`. Each is a good run from the set with one
known flaw added that still passes `terraform validate`: an unused NAT gateway, a missing API
Gateway invoke permission, a stub handler, or `dynamodb:*` on `*`. The judge is not told they exist.
The rubric does not treat extra resources as a fault in themselves; it asks whether each one has a
clear benefit, so a planted addition with no possible use is the only over-building the check
counts on.

The judge's results are in `2026-12-10-main-three-models/judge/`: every judgment with its evidence,
the repeats, `joined.csv` (scores next to gate results), and `JUDGE-RESULTS.md` with the reading.
