# IacAgent

Command-line tool that generates AWS Terraform from a prompt. Agents propose the code. Fixed gates accept or reject it. The tool never runs `terraform apply` or `terraform destroy`.

`generate` runs the trio profile: an orchestrator, a developer, and a security reviewer. OpenRouter is the default provider. A run uses a local model only when you pass `--endpoint`. The host retries while gates fail, then writes `run.json` and, on failure, `escalation.md`.

## Prerequisites

- .NET SDK 10
- Terraform and Checkov on `PATH`. `generate` and `doctor` need both.
- Infracost on `PATH` when you pass `--budget`. `doctor` reports it either way.
- Trivy on `PATH` when you want the benchmark's second architecture score. `doctor` reports it and does not fail when it is missing.
- `OPENROUTER_API_KEY` when you stay on OpenRouter. A local model needs `--endpoint` instead.

A pip install of Checkov on Windows puts `checkov.cmd` in the Python `Scripts` directory. That directory has to be on `PATH`.

## Configuration

Command flags override environment variables, which override `iacagent.json` in the current directory.

| Flag | Environment variable | Meaning |
|---|---|---|
| `--profile` | `IACAGENT_PROFILE` | `solo`, `trio`, or `full`. Default `trio`. |
| `--out` | `IACAGENT_OUT` | Output directory. Default `./out`. |
| `--model-strong` | `IACAGENT_MODEL_STRONG` | Strong-tier model id. |
| `--model-cheap` | `IACAGENT_MODEL_CHEAP` | Cheap-tier model id. |
| `--endpoint` | `IACAGENT_ENDPOINT` | Local model server. Omit it to use OpenRouter. |
| `--max-retries` | `IACAGENT_MAX_RETRIES` | Repair limit. Uses the profile value, usually `3`, when omitted. |
| `--max-tokens` | `IACAGENT_MAX_TOKENS` | Token limit for the run. Uses the profile value when omitted. |
| `--security` | `IACAGENT_SECURITY` | Checkov policy: `baseline` or `strict`. Default `baseline`. |
| `--temperature` | `IACAGENT_TEMPERATURE` | Model temperature from `0` to `2`, or `none`. Default `0.2`. |
| `--budget` | `IACAGENT_BUDGET` | Maximum estimated cost in USD per month. Omit it to skip Infracost. |
| `--auto-approve` | `IACAGENT_AUTO_APPROVE` | Skip interactive questions. Without it, the orchestrator can ask follow-ups. Press Enter to accept a default. It stops after three follow-up rounds. |
| `--verbose` | `IACAGENT_VERBOSE` | Debug logs. |

The API key is only `OPENROUTER_API_KEY`. It is not read from the JSON file or from a flag.

`pricing` in `iacagent.json` is USD per one million tokens, keyed by the exact model id. A run uses it when the provider does not report a cost. A model missing from the table leaves `costUsd` out of `run.json`. A negative or missing rate is a configuration error (exit code 20).

```json
{
  "pricing": {
    "provider/model": {
      "inputPerMillion": 0.2,
      "outputPerMillion": 0.8
    }
  }
}
```

## Commands

```text
dotnet run --project src/IacAgent.Cli -- doctor
dotnet run --project src/IacAgent.Cli -- generate "API Gateway with a Lambda" --profile trio --out ./out
```

`doctor` exits with code `20` when Terraform, Checkov, or model access is missing, and it prints a fix for each problem. When model access is fine it makes one short paid call to the strong model, declaring a tool and asking for it, and reports `function-calling` as ok when the model calls it. That check is advisory and never fails `doctor`: a model without tool support only makes a tools comparison meaningless. Set `IACAGENT_MODEL_STRONG` to probe a different model. `generate` writes `run.json`. The schema is in [docs/run-json.md](docs/run-json.md).

```text
dotnet run --project src/IacAgent.Cli -- review --plan plan.json
```

`review` redacts the plan, runs Checkov on the Terraform next to it (`--source` overrides that directory), and asks the cheap model to explain the findings. A secret in the plan is replaced with `[redacted]` before it reaches the model or the console.

```text
dotnet run --project src/IacAgent.Cli -- bench --suite benchmarks/hello-suite.json
```

`bench` runs every combination in the suite, one at a time, and writes `results.csv`. It exits `0` when the suite finishes, including when individual runs fail. `--resume <folder>` continues a suite and skips a combination that already has `run.json` for the same prompt. A different prompt is run again. An invalid suite file exits `20`. A task may include `seed`, a list of `{path, content}` files placed in the directory before the run, so a task can start from existing Terraform. `scanners` is `checkov` or `checkov+trivy`. When it is omitted, Trivy is scored and is not shown to any agent. `checkov+trivy` shows the advisory Trivy findings to the security reviewer only. The copy of each run also lands in `.iacagent/runs/<runId>/`. `run.json` stays at the output root, which is what `bench` reads.

A task may set `expect`, a list of checks against the generated `.tf` files and handler source (`.py`, `.js`, `.mjs`, `.ts`, and the `.tf` text). A check is a group of types, such as `["aws_sqs_queue"]`, or an object with `types`, optional `min` (default 1), and optional `attr`. `types` is one type or a list of alternatives. `attr` maps an attribute to a literal glob; `*` matches any text, and a nested block is `block.attribute`. A repeated block keeps every copy, and the check passes when any copy matches. A list passes when any item matches the pattern. A map passes on `map.key`. One resource has to satisfy every attribute. `any` is a list of checks and passes when one of them does. `routes` is a list of exact `METHOD /path` keys. A REST resource starts a path when its `parent_id` is the API's `root_resource_id` or a `data "aws_api_gateway_resource"` lookup of the root. `text` is a list of strings that must all appear in the handler source. `textAny` passes when any one of its strings appears. `link` is one of `two-python-roles`, `api-to-lambda`, `post-to-queue`, `queue-to-consumer`, `orders-table`, or `receipt`. `pointsAt` passes when an attribute named in `via` on a `from` resource references a `to` resource, directly or through a `data` block it reads, such as `policy = data.aws_iam_policy_document.x.json`. `from` and `via` may each be a list of alternatives. `toAttr` globs that target. An optional `min` counts distinct targets: `{"from":"aws_lambda_function","via":"role","to":"aws_iam_role","min":3}` passes only when the functions reach three different roles. `differentFrom` is a second pointer, and the two targets must be different resources. An optional `weight`, default 1, must be greater than 0. The intent fraction `sIntent` is the weight of the passed checks divided by the weight of every check. A whole attribute that is `local.name`, `var.name`, `${local.name}`, or `${var.name}` is replaced by that literal before the check. Any other `${...}` stays unresolved, so a name that exists only after apply does not match. Links are references in the configuration, such as `aws_lambda_function.api.invoke_arn`. `results.csv` has `intentMet` (`true`, `false`, or empty when `expect` is omitted) and `missingGroups` (the failing checks, joined with `|`). These columns do not change the gate outcome. The sheet starts with `prompt` and ends with `tGenMs`, `tCliMs`, and `sPerf`. `tGenMs` is model time after the first streamed token. `tCliMs` is Terraform validate plus Checkov. `sPerf` falls in a straight line from 1 at 0 seconds to 0 at 5 minutes of that sum. Retries are included in that time. They are not a separate penalty. `V` is 1 when validate passed and `run.json` records at least one resource, otherwise 0. `sFunc` is `V × sIntent`, and that cell is empty when the task has no `expect` list. `sQuality` is `100 × sFunc × (0.70 + 0.30 sArch)`, so security can lower a perfect functional score by at most 30 percent. It is empty unless the outcome is `Succeeded`: a rejected run has an outcome, not a quality, and scoring it 0 put "did not work" on the same scale as "worked badly". `sPerf` is reported but is not inside `sQuality`, because decode and tool time describe the run that produced the configuration rather than the configuration itself, and time is already counted on the cost side of the research question. `e` is `sQuality / costUsd^0.5`. `monthlyFixedUsd` is the estimated monthly charge that follows from the configuration alone, from an Infracost scan with no usage file: a NAT gateway, an RDS instance, provisioned capacity. Anything metered per request or per gigabyte reads as zero there, so on a serverless design the honest figure is `0`. `monthlyLoadUsd` is the same configuration priced at the task's load. A task sets `usage` to `internal` (10 thousand requests a month), `small` (1 million, the default), or `busy` (50 million), as its author reads it from the prompt; the `usage` column shows which. Every Lambda, API and queue sees that request count. Logs and table items are about 1 KB per request, so `small` is 1 GB of logs per log group and 1 GB per table. Buckets hold the tier's object storage: 1, 50 or 500 GB. A block with `count` or `for_each` is priced for every instance. Every arm is priced at that load, not at the load a model guessed, so the column compares designs rather than guesses. A usage-metered type with no load-table row leaves that cell empty rather than zero, because zero would understate it. They are two columns so a reader always knows which assumption a number carries; the 7 December baseline recorded only the first. Both scans run on a scratch copy and never write into the result folder. It is only asked for when validate passed, because Infracost's parser can spend minutes on a configuration that does not. The last column, `error`, is the reason a combination failed. It is empty when the run has no error. Time is not inside `sQuality`; it is reported separately as `tGenMs`, `tCliMs` and `sPerf`. A missing cost, a zero cost, or a missing part of the quality mix leaves `sQuality` or `e` empty. `sArch` and `sTrivy` use the same penalty on failed checks: 0.30 for each critical finding, 0.25 for each high finding, 0.02 for each medium finding, and 0.01 for each low finding. Each check is counted once per resource. Medium and low together stop at 0.60. That ceiling was 0.30, which every run reached, leaving `sArch` a constant 0.70. The penalty is subtracted from 1, floored at 0, then multiplied by `V`. A missing scanner leaves its cell empty. Beside each score the sheet carries the grades behind it — `ckvCritical`, `ckvHigh`, `ckvMedium`, `ckvLow` and the same four for Trivy — so 0.70 can be read as one critical finding rather than thirty minor ones. These are rule instances, not distinct fixes: one missing `aws_s3_bucket_public_access_block` appears as four high Trivy findings. The paper states the Checkov coefficients and leaves the Trivy scale to be set separately; this tool uses the same coefficients for both. Neither architecture score changes the gate outcome.

`temperatures` is a list of numbers from 0 to 2, or the string `none` for a model that rejects the parameter. `maxRetries`, for example `[0, 3]`, is another combination. It is a folder after the security level and a `maxRetries` column. Each value is the repair limit for that run. When the list is omitted, the column is empty and the profile's own limit is used. `0` records the first attempt, before any repair. `runTimeoutMinutes` defaults to `15`. A run that exceeds it is `Cancelled` with the error `timed out after N minutes`, `run.json` is still written, and the suite continues.

Exit codes: `0` success, `10` gate failure, `11` budget exceeded, `12` needs a human, `13` declined because the request is not AWS infrastructure, `20` configuration or a missing prerequisite, `1` unexpected error.

## Extending

Register the new type from `IacAgent.Cli`. Do not edit Host or Core for these.

| To add | Do this | Do not edit |
|---|---|---|
| An agent | Implement `IAgent`, add its prompt file, and register it. | Host, Core |
| A gate | Implement `IGate` with a unique `Order` and register it. | Host, Core, other gates |
| A profile | Implement `IProfileDefinition` and register it. Select it with `--profile <name>`. | Host, Core, `ProfileCatalog` |
| A model provider | Add a plugin whose `AddXxx` method registers an `IModelRouter`. | Host, Core, other plugins |
| A redaction rule | Implement `IRedactionRule` and register it. | Host, Core |

## Spike

`spikes/IacAgent.Spike` is the Phase 0 probe and is not part of `IacAgent.sln`. It can call OpenRouter and Ollama in one run. The `iacagent` command does not.
