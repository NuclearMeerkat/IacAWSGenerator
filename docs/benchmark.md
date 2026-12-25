# Benchmark reference

`bench` runs every combination in a suite file, one at a time, and writes `results.csv`.

```text
dotnet run --project src/IacAgent.Cli -- bench --suite benchmarks/hello-suite.json
```

It exits `0` when the suite finishes, including when individual runs fail. An invalid suite file exits `20`. `--resume <folder>` continues a suite and skips a combination that already has `run.json` for the same prompt; a different prompt is run again. The copy of each run also lands in `.iacagent/runs/<runId>/`. `run.json` stays at the output root, which is what `bench` reads.

## Suite file

A suite lists arms, models, tasks and the values to combine. See `benchmarks/main-suite.json` for a complete example.

- **Arms** name a profile and may set `ungated` (gates only recorded, first result kept) and `tools`.
- **`temperatures`** is a list of numbers from 0 to 2, or the string `none` for a model that rejects the parameter.
- **`maxRetries`**, for example `[0, 3]`, is another combination. It becomes a folder after the security level and a `maxRetries` column. Each value is the repair limit for that run. When the list is omitted, the column is empty and the profile's own limit is used. `0` records the first attempt, before any repair.
- **`runTimeoutMinutes`** defaults to `15`. A run that exceeds it is `Cancelled` with the error `timed out after N minutes`, `run.json` is still written, and the suite continues.
- **`seed`** on a task is a list of `{path, content}` files placed in the directory before the run, so a task can start from existing Terraform.
- **`scanners`** is `checkov` or `checkov+trivy`. When it is omitted, Trivy is scored and is not shown to any agent. `checkov+trivy` shows the advisory Trivy findings to the security reviewer only.
- **`usage`** sets the load used for pricing: `internal` (10 thousand requests a month), `small` (1 million, the default), or `busy` (50 million), as the task's author reads it from the prompt.

## Intent checks (`expect`)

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

## Scores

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

- `sQuality` is empty unless the outcome is `Succeeded`: a rejected run has an outcome, not a quality, and scoring it 0 put "did not work" on the same scale as "worked badly". A missing cost, a zero cost, or a missing part of the quality mix leaves `sQuality` or `e` empty.
- Time is not inside `sQuality`, because decode and tool time describe the run that produced the configuration rather than the configuration itself, and time is already counted on the cost side of the research question. It is reported separately as `tGenMs`, `tCliMs` and `sPerf`.
- Each Checkov or Trivy check is counted once per resource. The medium-and-low cap was 0.30, which every run reached, leaving `sArch` a constant 0.70. A missing scanner leaves its cell empty.
- Beside each score the sheet carries the grades behind it — `ckvCritical`, `ckvHigh`, `ckvMedium`, `ckvLow` and the same four for Trivy — so 0.70 can be read as one critical finding rather than thirty minor ones. These are rule instances, not distinct fixes: one missing `aws_s3_bucket_public_access_block` appears as four high Trivy findings.
- The paper states the Checkov coefficients and leaves the Trivy scale to be set separately; this tool uses the same coefficients for both. Neither architecture score changes the gate outcome.

## `results.csv` columns

- The sheet starts with `prompt` and ends with `tGenMs`, `tCliMs`, `sPerf` and `error`.
- `tGenMs` is model time after the first streamed token. `tCliMs` is Terraform validate plus Checkov. Retries are included in that time; they are not a separate penalty.
- `intentMet` (`true`, `false`, or empty when `expect` is omitted) and `missingGroups` (the failing checks, joined with `|`). These columns do not change the gate outcome.
- `usage` shows which load the cost columns assume.
- `error` is the reason a combination failed. It is empty when the run has no error.

## Monthly cost columns

- `monthlyFixedUsd` is the estimated monthly charge that follows from the configuration alone, from an Infracost scan with no usage file: a NAT gateway, an RDS instance, provisioned capacity. Anything metered per request or per gigabyte reads as zero there, so on a serverless design the honest figure is `0`.
- `monthlyLoadUsd` is the same configuration priced at the task's load. Every Lambda, API and queue sees that request count. Logs and table items are about 1 KB per request, so `small` is 1 GB of logs per log group and 1 GB per table. Buckets hold the tier's object storage: 1, 50 or 500 GB. A block with `count` or `for_each` is priced for every instance.
- Every arm is priced at that load, not at the load a model guessed, so the column compares designs rather than guesses. A usage-metered type with no load-table row leaves that cell empty rather than zero, because zero would understate it.
- They are two columns so a reader always knows which assumption a number carries; the 7 December baseline recorded only the first.
- Both scans run on a scratch copy and never write into the result folder. They are only asked for when validate passed, because Infracost's parser can spend minutes on a configuration that does not.
