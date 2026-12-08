# Baselines

Benchmark runs kept verbatim because the code that produced them no longer exists. `bench/` is in
`.gitignore`, so anything not copied here is one `git clean` away from gone.

Each directory holds the whole run — `results.csv` plus every combination's generated Terraform,
`run.json`, handler source and reports — not just the table. 157 KB buys the ability to check a claim
against the actual configuration a model wrote.

---

## `2026-12-07-upload-inbox/`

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
