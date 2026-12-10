# Main suite, three models — results and reading

108 runs: 3 tasks × 4 arms × 3 models × 3 repeats, temperature 0.5, `baseline` security, Checkov
scanner. Run 10 December 2026, 01:21–11:23 UTC. Total model cost **$4.58**.

| | |
|---|---|
| Suite | `benchmarks/main-suite.json` |
| Tasks | `team-notes` (easy), `order-pipeline`, `photo-app` (hardest) |
| Arms | `solo` (ungated), `trio` (ungated), `full-notools`, `full` (with tools) |
| Models | `openai/gpt-4.1-mini`, `deepseek/deepseek-v4.1-flash-1017`, `google/gemini-3.1-pro-preview` (one model for both tiers) |
| Code | gpt-4.1-mini and DeepSeek at `84b9095`; Gemini at `c98b27f` (9 runs) and `9cafb50` (27 runs). Both later commits change only the suite, the price table and the intent scorer, not the pipeline. |
| Scoring | Every row rescored at `9cafb50`, after the `pointsAt` fix (see `docs/observations.md`). |
| Tools | Terraform 1.16.6, Checkov 3.3.30 |

The folder holds every combination's generated Terraform, handler source, `run.json`, `review.md`
and `.iacagent/context`. Left out: the `.iacagent/runs/` archive (a copy of the same files) and three
`.zip` files one model wrote next to its configuration.

"Valid" below means the last attempt passed every gate (validate, Checkov baseline, Infracost
budget) and declared at least one resource. Ungated arms are still gated for the record; they just
cannot repair.

---

## Results

### Valid Terraform (of 9)

| Arm | gpt-4.1-mini | DeepSeek | Gemini 3.1 Pro |
|---|---|---|---|
| solo | 1 | 7 | **9** |
| trio | 2 | 8 | 9 |
| full-notools | 6 | **9** | 9 |
| full | 6 | 9 | 9 |

### Valid on the first attempt (of 9)

| Arm | gpt-4.1-mini | DeepSeek | Gemini |
|---|---|---|---|
| solo | 1 | 7 | 9 |
| trio | 2 | 8 | 9 |
| full-notools | 0 | 6 | 9 |
| full | 2 | 8 | 9 |

### Per task (valid of 3: solo / trio / full-notools / full)

| Task | gpt-4.1-mini | DeepSeek | Gemini |
|---|---|---|---|
| team-notes | 1 / 2 / 3 / 3 | 2 / 3 / 3 / 3 | 3 / 3 / 3 / 3 |
| order-pipeline | 0 / 0 / 3 / 1 | 3 / 3 / 3 / 3 | 3 / 3 / 3 / 3 |
| photo-app | 0 / 0 / 0 / 2 | 2 / 2 / 3 / 3 | 3 / 3 / 3 / 3 |

### Cost, time, quality (mean per run)

| Model | Arm | Cost | Time | Attempts | Intent met | sArch | Trivy high+crit |
|---|---|---|---|---|---|---|---|
| gpt-4.1-mini | solo | $0.0036 | 62 s | 1.0 | 8/9 | 0.09 | 1.9 |
| | trio | $0.0070 | 74 s | 1.0 | 9/9 | 0.19 | 2.7 |
| | full-notools | $0.0218 | 150 s | 2.8 | 9/9 | 0.50 | 1.3 |
| | full | $0.0364 | 277 s | 2.6 | 9/9 | 0.53 | 1.8 |
| DeepSeek | solo | $0.0022 | 87 s | 1.0 | 7/9 | 0.48 | 1.3 |
| | trio | $0.0051 | 162 s | 1.0 | 7/9 | 0.54 | 1.7 |
| | full-notools | $0.0054 | 173 s | 2.3 | 9/9 | 0.63 | 1.2 |
| | full | $0.0063 | 199 s | 1.7 | 8/9 | 0.63 | 1.2 |
| Gemini | solo | $0.0430 | 86 s | 1.0 | 7/9 | 0.70 | 1.3 |
| | trio | $0.0884 | 120 s | 1.0 | 8/9 | 0.62 | 1.3 |
| | full-notools | $0.1355 | 162 s | 1.4 | 9/9 | 0.66 | 1.1 |
| | full | $0.1547 | 223 s | 1.4 | 8/9 | 0.68 | 0.9 |

"Attempts" includes the one revision a reviewer may request after a pass, so a run that passed first
time can still show 2. `sArch` is 0 for an invalid run, so on the weaker models it partly repeats the
validity column.

### Tool use in the `full` arm (9 runs each)

| Model | `check` calls | of which clean | `resource_schema` calls |
|---|---|---|---|
| gpt-4.1-mini | 15 | 3 | 7 |
| DeepSeek | 16 | 12 | 2 |
| Gemini | 10 | 9 | 0 |

`check` never reported a clean draft that the gates then blocked.

### Failures

- **System:** one gpt-4.1-mini `order-pipeline` run had Infracost time out (180 s) on its last two
  attempts. It was already failing validate. No crash, no lost run.
- **Interrupted:** Windows Update restarted the machine at 06:13 UTC during a Gemini run. That
  combination left no `run.json` and was rerun on resume; nothing else was affected.
- **Empty reply:** one DeepSeek `solo` run got an empty answer twice (`developerFailure` in its
  `run.json`).
- **Model failures:** every other failure is a real Terraform error in the model's code, mostly
  outdated AWS provider syntax from gpt-4.1-mini: inline S3 `acl`/`versioning`/`website`, `tags` and
  `stage_name` where they no longer exist, a `key_schema` block, `filebase64sha256` on zip files
  that are never built.

---

## Reading

**1. The value of the multi-agent, gated setup falls as the model gets stronger.**
For the weak model it is decisive (gpt-4.1-mini: 1/9 → 6/9 valid). For the middle model it is a
small top-up at almost no cost (DeepSeek: 7/9 → 9/9, +$0.003 a run). For the strong model it adds
nothing measurable: Gemini passed 36 of 36 runs, all on the first attempt, and `full` cost 3.6× what
`solo` did. That is the most direct answer this data gives to the research question.

**2. The gain comes from the gates and the repair loop, not from more agents.**
`trio` has three agents but no gates, and it barely moves validity (gpt 1 → 2, DeepSeek 7 → 8). The
jump appears only in the arms that can see a gate result and repair. The agents' clearest own effect
is on security: on the weaker two models `sArch` rises step by step from solo to full.

**3. The model matters more than the arm.** DeepSeek `solo` (7/9) beats gpt-4.1-mini `full` (6/9)
at about a sixteenth of the cost. Agents cannot supply provider knowledge a model lacks:
gpt-4.1-mini repeated the same retired syntax across repairs until the limit.

**4. Tools buy a better first draft, not a better result.**
No model passed more runs with tools than without. Tools raised first-attempt passes on the two
weaker models (gpt 0 → 2, DeepSeek 6 → 8) and cut DeepSeek's attempts from 2.3 to 1.7, but the
repair loop without tools reaches the same end. The price is 55–70% more input tokens, because every
tool round resends the conversation: +17% cost for DeepSeek, +67% cost and +85% time for
gpt-4.1-mini, which kept calling `check` on drafts it could not fix. Security scores with and
without tools are within 0.03 on every model. Gemini used `check` as confirmation (9 of 10 clean).
Tools would pay off only where repair attempts are scarce or a failed attempt is expensive.

**5. Cheapest reliable result:** DeepSeek `full-notools`, 9/9 valid at about $0.005 a run. Gemini
`solo` is equally reliable at about $0.043, roughly 8× more. gpt-4.1-mini `full` costs about $0.055
per valid result.

**6. Intent does not separate the arms.** 7–9 of 9 runs met every intent check in every cell once
the scorer followed references through `data` blocks. The misses that remain are spread across
checks; the largest group (3 `photo-app` runs with no API integration found pointing at a Lambda)
has not yet been checked for being a real miss or another scorer gap. Intent checks only the
configuration: at least one Gemini handler was a stub that returns `OK`, which no check reads.

## Limits

- 9 runs per cell at one temperature: strong directions, not significance. Repeat count would need
  to grow for tests between neighbouring cells (for example DeepSeek trio vs full).
- Three tasks, all serverless. `photo-app` and `order-pipeline` carry most of the separation.
- The validate gate treats Terraform **deprecation warnings** as blocking. 5 of the 18 failed
  ungated gpt-4.1-mini and DeepSeek runs failed on warnings alone. Counting them as passes would lift
  solo and trio somewhat; it does not change the readings above. This is an open decision.
- Prices are the configured table (`iacagent.json`), not OpenRouter's bill. OpenRouter's DeepSeek
  price has since moved to $0.045 / $0.25 per million tokens; the table used $0.0507 / $0.2028.
- Gemini is a preview model; its behaviour may change.
