# Pilot, three temperatures — results and reading

36 runs: 3 tasks × 4 arms × 3 temperatures (0.2, 0.6, 1.0) × 1 repeat, one model
(`openai/gpt-4.1-mini` for both tiers), `baseline` security. Run 9–10 December 2026,
17:17–00:32 UTC. Total model cost **$0.61**.

| | |
|---|---|
| Suite | `benchmarks/pilot-suite.json` (same tasks and arms as the main suite) |
| Code | `solo`, `trio`, `full-notools` at `3173bea` (one `team-notes` `full-notools` rerun at `a9fe09f`); `full` at `dff5282` |
| Scoring | Rescored at `9cafb50`; the `pointsAt` fix changed no value in this run |
| Tools | Terraform 1.16.6, Checkov 3.3.30 |

**Read the `full` arm with care.** It ran at `dff5282`, before the tool set was cut to `check`,
`resource_schema` and `read_project_file` (`3450ba0`) and before the fix that reads the model's final
answer instead of every round trip joined (`fecb1bd`). Its tools comparison is not the one in the
main suite. Within this run the temperature comparison is still fair, because every temperature of
an arm ran on the same code.

The folder holds every combination's generated Terraform, handler source, `run.json`, `review.md`
and `.iacagent/context`, without the `.iacagent/runs/` archive copies.

---

## Results

### By temperature (12 runs each)

| Temperature | Valid | Valid first attempt | Intent met | sArch | Cost/run | Time/run |
|---|---|---|---|---|---|---|
| 0.2 | 6/12 | 0/12 | 12/12 | 0.30 | $0.0177 | 146 s |
| 0.6 | **8/12** | 4/12 | 11/12 | 0.45 | $0.0162 | 135 s |
| 1.0 | 7/12 | 4/12 | 10/12 | 0.44 | $0.0171 | 144 s |

### Temperature × arm (valid of 3)

| Temperature | solo | trio | full-notools | full |
|---|---|---|---|---|
| 0.2 | 0 | 0 | 3 | 3 |
| 0.6 | 1 | 1 | 3 | 3 |
| 1.0 | 1 | 1 | 3 | 2 |

### By arm (9 runs each)

| Arm | Valid | Intent met | sArch | Cost/run | Time/run |
|---|---|---|---|---|---|
| solo | 2/9 | 7/9 | 0.18 | $0.0034 | 68 s |
| trio | 2/9 | 8/9 | 0.18 | $0.0080 | 90 s |
| full-notools | 9/9 | 9/9 | 0.64 | $0.0195 | 151 s |
| full | 8/9 | 9/9 | 0.58 | $0.0371 | 259 s |

Outcomes: 18 `Emitted` (ungated arms), 17 `Succeeded`, 1 `GateFailed`.

---

## Reading

**1. Temperature is a small effect next to the arm.** The spread between temperatures is two valid
runs out of twelve; the spread between arms is seven out of nine. With one run per cell, a
difference of one run is noise.

**2. The low end looks worst, not best.** 0.2 had no first-attempt pass in 12 runs, against 4 at 0.6
and at 1.0, and the lowest `sArch`. A plausible reading is that a near-deterministic model repeats
the same wrong syntax, while a little randomness lets a repair or an ungated draft land on a valid
form. The data is too thin to claim it; it is a hypothesis for a larger run.

**3. 1.0 starts to cost intent.** Intent misses rise from 0 to 1 to 2 as the temperature goes up.

**4. Choice for the main suite.** Mid-range was the best compromise, so the main suite fixed the
temperature at **0.5** and spent its runs on repeats and models instead of temperatures.

**5. The arm pattern matches the main suite.** Ungated arms stay at 2/9; both gated arms reach 8–9/9
for gpt-4.1-mini; tools double the cost and add 70% to the time without a validity gain.

## Limits

- One model, one repeat per cell. Temperature effects can differ by model; the main suite did not
  vary temperature.
- The `full` arm ran on pre-redesign tools (see above).
- Same deprecation-warning caveat as the main suite: the validate gate blocks on warnings.
