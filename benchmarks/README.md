# Benchmark

Does a team of agents write better Terraform than one agent, and what does it cost? This folder holds the answer so far: the results, the data behind them, and the suites to run it again.

## In short

- **Checks and repairs help weaker models most.** For GPT-4.1 mini, valid results rose from 3 of 18 without repairs to 12 of 18 with them. Gemini 3.1 Pro passed every run in every setup, so the extra agents only added cost.
- **More agents alone changed little.** Three agents without repairs did barely better than one.
- **The model matters more than the setup.** DeepSeek with one agent beat GPT-4.1 mini with the full team, at about a sixteenth of the cost.
- **Passing every check does not mean the system works.** 27 of Gemini's 36 passing runs shipped a Lambda handler that does nothing.

## What was tested

108 runs on 10 December 2026: 3 models × 4 setups × 3 tasks × 3 repeats, at temperature 0.5. All model calls together cost $4.58.

| Setup | Agents | Repairs after a failed check | Developer tools |
|---|---|---|---|
| `solo` | developer | no | no |
| `trio` | orchestrator, developer, security reviewer | no | no |
| `full-notools` | orchestrator, architect, developer, security and FinOps reviewers | yes | no |
| `full` | same as `full-notools` | yes | yes |

`solo` and `trio` ran with `--ungated`: their first result was checked and recorded, but never repaired. In normal use every profile is gated, so these two rows do not show how `--profile solo` or `--profile trio` performs for a user.

| Task | Request |
|---|---|
| `team-notes` | A small internal HTTP API with one Lambda and one table |
| `order-pipeline` | A web shop backend: REST API, queue, three Lambdas, table, receipts in S3 |
| `photo-app` | A one-line request for a photo-sharing backend, with the design left open |

The full prompts are in [`main-suite.json`](main-suite.json). Tools: Terraform 1.16.6 and Checkov 3.3.30.

## Results

A run is **valid** when its last attempt passed validate, the Checkov baseline and the cost budget, and declared at least one resource.

### Valid runs

Out of 9 per cell, with the 95% confidence interval (Wilson).

| Setup | GPT-4.1 mini | DeepSeek V4.1 Flash | Gemini 3.1 Pro |
|---|---|---|---|
| `solo` | 1 (2–44%) | 7 (45–94%) | 9 (70–100%) |
| `trio` | 2 (6–55%) | 8 (56–98%) | 9 (70–100%) |
| `full-notools` | 6 (35–88%) | 9 (70–100%) | 9 (70–100%) |
| `full` | 6 (35–88%) | 9 (70–100%) | 9 (70–100%) |

Both setups without repairs against both with repairs (Fisher's exact test, two-sided):

| Model | Without repairs | With repairs | p |
|---|---|---|---|
| GPT-4.1 mini | 3 / 18 | 12 / 18 | 0.006 |
| DeepSeek V4.1 Flash | 15 / 18 | 18 / 18 | 0.23 |
| Gemini 3.1 Pro | 18 / 18 | 18 / 18 | 1.0 |

Only the GPT-4.1 mini difference is clear. The test treats runs as independent, although they share three tasks, so read it as a guide.

### Cost, time and size

Mean per run. *First try* is the number of runs, out of 9, that passed on the first attempt.

| Model | Setup | First try | Cost | Time | Input tokens | Output tokens | Resources |
|---|---|---|---|---|---|---|---|
| GPT-4.1 mini | `solo` | 1 | $0.0036 | 62 s | 603 | 2,076 | 17.7 |
| | `trio` | 2 | $0.0070 | 74 s | 5,073 | 3,097 | 20.7 |
| | `full-notools` | 0 | $0.0218 | 150 s | 19,547 | 8,748 | 23.0 |
| | `full` | 2 | $0.0364 | 277 s | 30,411 | 15,149 | 22.6 |
| DeepSeek V4.1 Flash | `solo` | 7 | $0.0022 | 87 s | 766 | 10,726 | 22.9 |
| | `trio` | 8 | $0.0051 | 162 s | 7,139 | 23,290 | 24.1 |
| | `full-notools` | 6 | $0.0054 | 173 s | 21,659 | 21,406 | 25.8 |
| | `full` | 8 | $0.0063 | 199 s | 36,682 | 21,961 | 23.6 |
| Gemini 3.1 Pro | `solo` | 9 | $0.0430 | 86 s | 634 | 3,481 | 17.2 |
| | `trio` | 9 | $0.0884 | 120 s | 5,865 | 6,387 | 20.9 |
| | `full-notools` | 9 | $0.1355 | 162 s | 10,968 | 9,460 | 21.3 |
| | `full` | 9 | $0.1547 | 223 s | 15,032 | 10,385 | 19.4 |

The cheapest setup with 9 of 9 valid runs was DeepSeek with `full-notools`, at about half a cent per run.

Letting the developer call the checks while drafting (`full`) gave the two weaker models more first-try passes, but no more valid runs in the end, for 37–69% more input tokens.

### Why temperature 0.5

A pilot on 9 December ran the same tasks and setups on GPT-4.1 mini at three temperatures, 12 runs each:

| Temperature | Valid | First try |
|---|---|---|
| 0.2 | 6 / 12 | 0 |
| 0.6 | **8 / 12** | 4 |
| 1.0 | 7 / 12 | 4 |

0.6 did best, but by a margin too small to prove much. We took 0.5 as a round middle value for the main run, and it is now the tool's default. 0.5 itself was not part of the pilot.

### Review by an LLM judge

Automatic checks cannot tell whether the handler code works or the design makes sense. Claude therefore reviewed every run like a pull request. It saw only the request and the generated files, in shuffled order, without the model or setup.

| Model | Passed the checks | Judge score (of 10) | Approve with changes / reject | Stub or broken handler |
|---|---|---|---|---|
| GPT-4.1 mini | 15 / 36 | 3.1 | 3 / 33 | 29 |
| DeepSeek V4.1 Flash | 33 / 36 | **6.6** | 34 / 2 | 2 |
| Gemini 3.1 Pro | **36 / 36** | 3.9 | 8 / 28 | 27 |

- **The empty handlers are partly the tool's fault.** The orchestrator prompt says this is "not a programming tool" and asks for small handlers. Gemini took that literally; DeepSeek followed the user's request.
- **On infrastructure alone the setups are close,** from 3.1 of 5 for `solo` to 3.4 for `full-notools`.
- **Extra resources were rarely a problem.** There were about three per run, and the judge found 88% of them justified.
- **Common gaps in every setup:** no authentication on the API (78 of 108 runs) and no input validation (49).

No human expert scored the runs. The judge was checked in two ways instead: it found all 8 defects planted in copies of good runs, and gave the same verdict on all 12 runs it reviewed twice.

## Limits

- Nine runs per cell show a direction, not small differences between neighbouring setups.
- The three tasks are all serverless and start from an empty directory. Changing existing Terraform was not measured.
- One temperature, 0.5. See [Why temperature 0.5](#why-temperature-05).
- The validate gate also blocks on Terraform deprecation warnings. Five of the 18 failed `solo` and `trio` runs failed on warnings alone.
- One judge model, with no human calibration.
- Costs come from the price table in `iacagent.json`, not from a bill.

## Data

| Path | Contents |
|---|---|
| [`results/runs.csv`](results/runs.csv) | All 108 runs, one per row. Columns are explained below. |
| [`results/judge-scores.csv`](results/judge-scores.csv) | The judge's scores for each run. `C1` request followed, `C2` handler code, `C3` would deploy and work, `C4` security, `C5` design, `C6` maintainability, each from 1 to 5. |
| [`results/examples/passed`](results/examples/passed) | DeepSeek, `order-pipeline`: 30 resources and three working handlers, $0.009 |
| [`results/examples/passed-with-stub-handler`](results/examples/passed-with-stub-handler) | Gemini, `team-notes`: passes every check, but the handler only returns `OK` |
| [`results/examples/failed`](results/examples/failed) | GPT-4.1 mini, `photo-app`: down from 8 blocking issues to 1, then out of repairs. See `escalation.md`. |

The generated Terraform of all 108 runs, the judge's prompt and its written evidence are in the [repository history](https://github.com/NuclearMeerkat/IacAWSGenerator/tree/28e3d13/docs/baselines).

## Run a benchmark

```text
iacagent bench --suite benchmarks/smoke-suite.json
```

That suite makes three runs. `bench` calls a paid model for every combination, one at a time, and writes `results.csv` under `bench/`. It needs everything `generate` needs, plus Infracost when a task has a budget. Trivy is optional and fills the second security score.

It exits `0` when the suite finishes, even if individual runs fail, and `20` when the suite file is invalid. `--resume <folder>` continues a suite and skips every combination that already has a `run.json` for the same prompt.

| Suite | Use |
|---|---|
| `smoke-suite.json` | One task with each profile, three runs. Start here. |
| `hello-suite.json` | Five small tasks at three temperatures, 45 runs |
| `main-suite.json` | The 108 runs above |
| `pilot-suite.json` | The same three tasks at several temperatures, one model |
| `separating-suite.json` | Harder tasks, including one that starts from existing Terraform |
| `upload-inbox.json` | One file-upload task with each profile, three repeats |

### Suite file

A suite lists arms, models, tasks and the values to combine. See [`main-suite.json`](main-suite.json) for a complete example.

- **Arms** name a profile and may set `ungated` (gates only recorded, first result kept) and `tools`.
- **`temperatures`** is a list of numbers from 0 to 2, or the string `none` for a model that rejects the parameter.
- **`maxRetries`**, for example `[0, 3]`, is another combination. It becomes a folder after the security level and a `maxRetries` column. Each value is the repair limit for that run. When the list is omitted, the column is empty and the profile's own limit is used. `0` records the first attempt, before any repair.
- **`runTimeoutMinutes`** defaults to `15`. A run that exceeds it is `Cancelled` with the error `timed out after N minutes`, `run.json` is still written, and the suite continues.
- **`seed`** on a task is a list of `{path, content}` files placed in the directory before the run, so a task can start from existing Terraform.
- **`scanners`** is `checkov` or `checkov+trivy`. When it is omitted, Trivy is scored and is not shown to any agent. `checkov+trivy` shows the advisory Trivy findings to the security reviewer only.
- **`usage`** sets the load used for pricing: `internal` (10 thousand requests a month), `small` (1 million, the default), or `busy` (50 million), as the task's author reads it from the prompt.

### Intent checks (`expect`)

A task may set `expect`, a list of checks against the generated `.tf` files and handler source (`.py`, `.js`, `.mjs`, `.ts`, and the `.tf` text).

- A check is a group of types, such as `["aws_sqs_queue"]`, or an object with `types`, optional `min` (default 1), and optional `attr`. `types` is one type or a list of alternatives.
- `attr` maps an attribute to a literal glob; `*` matches any text, and a nested block is `block.attribute`. A repeated block keeps every copy, and the check passes when any copy matches. A list passes when any item matches the pattern. A map passes on `map.key`. One resource has to satisfy every attribute.
- `any` is a list of checks and passes when one of them does.
- `routes` is a list of exact `METHOD /path` keys. A REST resource starts a path when its `parent_id` is the API's `root_resource_id` or a `data "aws_api_gateway_resource"` lookup of the root.
- `text` is a list of strings that must all appear in the handler source. `textAny` passes when any one of its strings appears.
- `link` is one of `two-python-roles`, `api-to-lambda`, `post-to-queue`, `queue-to-consumer`, `orders-table`, or `receipt`.
- `pointsAt` passes when an attribute named in `via` on a `from` resource references a `to` resource, directly or through a `data` block it reads, such as `policy = data.aws_iam_policy_document.x.json`. `from` and `via` may each be a list of alternatives. `toAttr` globs that target. An optional `min` counts distinct targets: `{"from":"aws_lambda_function","via":"role","to":"aws_iam_role","min":3}` passes only when the functions reach three different roles. `differentFrom` is a second pointer, and the two targets must be different resources.
- An optional `weight`, default 1, must be greater than 0.

A whole attribute that is `local.name`, `var.name`, `${local.name}`, or `${var.name}` is replaced by that literal before the check. Any other `${...}` stays unresolved, so a name that exists only after apply does not match. Links are references in the configuration, such as `aws_lambda_function.api.invoke_arn`.

### Scores

| Score | Definition |
|---|---|
| `V` | 1 when validate passed and `run.json` records at least one resource, otherwise 0. |
| `sIntent` | Weight of the passed checks divided by the weight of every check. |
| `sFunc` | `V × sIntent`. Empty when the task has no `expect` list. |
| `sArch`, `sTrivy` | `V × max(0, 1 − penalty)`, the penalty being 0.30 per critical finding, 0.25 per high, 0.02 per medium and 0.01 per low, medium and low together capped at 0.60. |
| `sQuality` | `100 × sFunc × (0.70 + 0.30 sArch)`, so security can lower a perfect functional score by at most 30 percent. |
| `e` | `sQuality / costUsd^0.5`. |
| `sPerf` | Falls in a straight line from 1 at 0 seconds to 0 at 5 minutes of `tGenMs + tCliMs`. |

Notes on the scores:

- `sQuality` is empty when the run was rejected or its last attempt failed validate: such a run has an outcome, not a quality, and a 0 would mix "did not work" with "worked badly". A missing cost, a zero cost, or a missing part of the quality mix leaves `sQuality` or `e` empty.
- Time is not inside `sQuality`, because decode and tool time describe the run that produced the configuration rather than the configuration itself, and time already counts as a cost. It is reported separately as `tGenMs`, `tCliMs` and `sPerf`.
- Each Checkov or Trivy check is counted once per resource. A missing scanner leaves its cell empty.
- Beside each score the sheet carries the grades behind it — `ckvCritical`, `ckvHigh`, `ckvMedium`, `ckvLow` and the same four for Trivy — so 0.70 can be read as one critical finding rather than thirty minor ones. These are rule instances, not distinct fixes: one missing `aws_s3_bucket_public_access_block` appears as four high Trivy findings.
- Checkov and Trivy use the same coefficients. Neither architecture score changes the gate outcome.

### `results.csv` columns

- The sheet starts with `prompt` and ends with `tGenMs`, `tCliMs`, `sPerf` and `error`.
- `tGenMs` is model time after the first streamed token. `tCliMs` is Terraform validate plus Checkov. Retries are included in that time; they are not a separate penalty.
- `intentMet` (`true`, `false`, or empty when `expect` is omitted) and `missingGroups` (the failing checks, joined with `|`). These columns do not change the gate outcome.
- `usage` shows which load the cost columns assume.
- `error` is the reason a combination failed. It is empty when the run has no error.

### Monthly cost columns

- `monthlyFixedUsd` is the estimated monthly charge that follows from the configuration alone, from an Infracost scan with no usage file: a NAT gateway, an RDS instance, provisioned capacity. Anything metered per request or per gigabyte reads as zero there, so on a serverless design the honest figure is `0`.
- `monthlyLoadUsd` is the same configuration priced at the task's load. Every Lambda, API and queue sees that request count. Logs and table items are about 1 KB per request, so `small` is 1 GB of logs per log group and 1 GB per table. Buckets hold the tier's object storage: 1, 50 or 500 GB. A block with `count` or `for_each` is priced for every instance.
- Every arm is priced at that load, not at the load a model guessed, so the column compares designs rather than guesses. A usage-metered type with no load-table row leaves that cell empty rather than zero, because zero would understate it.
- They are two columns so a reader always knows which assumption a number carries.
- Both scans run on a scratch copy and never write into the result folder. They are only asked for when validate passed, because Infracost's parser can spend minutes on a configuration that does not.
