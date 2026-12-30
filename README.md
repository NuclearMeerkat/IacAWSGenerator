# IacAgent

Command-line tool that turns a plain-language request into AWS Terraform. Language-model agents propose and repair the code; fixed, deterministic gates decide whether it is accepted. The tool never runs `terraform apply` or `terraform destroy` and needs no AWS credentials.

Built on .NET 10 as a core with plugins: a new agent, gate, profile, model provider or redaction rule is a new class, not an edit to the core.

## How it works

1. **Orchestrator** turns the request into requirements (`requirements.json`), records assumptions, and declines anything that is not AWS infrastructure.
2. **Developer** writes the `.tf` files and any handler code they need.
3. **Gates** run in a fixed order on every attempt. Agents cannot skip, reorder or overrule them.

   | Order | Gate | Checks |
   |---|---|---|
   | 10 | validate | `terraform fmt`, `init -backend=false`, `validate` |
   | 20 | Checkov | security; only rules on the blocking list stop a run |
   | 30 | Infracost | estimated monthly cost against `--budget` (only when a budget is set) |

   When a local `terraform.tfstate` exists, the host also builds a plan without contacting AWS and blocks any change that destroys or replaces an existing resource.
4. **Repair loop.** On a blocking finding the developer gets only those findings and the files that contain them, and tries again, up to the repair limit (3 by default). The same finding twice in a row stops the loop early.
5. **Reviewers** (security, FinOps) comment on a passing result in `review.md`. They may ask for one revision; if it fails a gate, the passing version is kept.
6. The host writes the files, `run.json` (every attempt, verdict, token and cost) and, on failure, `escalation.md`.

Profiles choose the agents; the gates are the same for all of them.

| Profile | Agents |
|---|---|
| `solo` | developer |
| `trio` | orchestrator, developer, security reviewer |
| `full` (default) | orchestrator, architect, developer, security reviewer, FinOps reviewer |

## Quick start

Prerequisites:

- .NET SDK 10
- Terraform and Checkov. `generate` and `doctor` need both.
- Infracost. When you pass `--budget`.
- Trivy. For now only for the benchmark's second security score.
- An OpenRouter API key in `OPENROUTER_API_KEY`, or a local model server passed with `--endpoint` (Ollama or any OpenAI-compatible server).

A pip install of Checkov on Windows puts `checkov.cmd` in the Python `Scripts` directory. That directory has to be on `PATH`.

### Install

Build the package once and install it as a global .NET tool:

```text
git clone https://github.com/NuclearMeerkat/IacAWSGenerator.git
cd IacAWSGenerator
dotnet pack src/IacAgent.Cli -c Release -o artifacts
dotnet tool install --global --add-source ./artifacts IacAgent
```

If `iacagent` is not found afterwards, add the .NET tools folder to `PATH`: `~/.dotnet/tools`, or `%USERPROFILE%\.dotnet\tools` on Windows. To update after pulling changes, uninstall with `dotnet tool uninstall --global IacAgent`, then pack and install again.

### First run

Check the setup, then generate something:

```text
iacagent doctor
iacagent generate "HTTP API with one Python Lambda and a DynamoDB table" --out ./out
```

The output directory then holds the Terraform, handler code, `review.md` and `run.json`, plus `.iacagent/` with the recorded requirements, decisions and a copy of each run. Deploying is left to you: `terraform init`, `terraform plan`, `terraform apply` with your own credentials.

By default the tool uses the `full` profile with `deepseek/deepseek-v4.1-flash-1017` at temperature `0.5`. In our [benchmark](benchmarks/README.md) that combination passed the checks in 9 of 9 runs, at about half a cent and three minutes each. For a faster run use `--profile solo` or `--profile trio`; choose another model with `--model-strong`.

### What `run.json` records

Every run writes `run.json`, even a failed or cancelled one. Secrets are redacted.

| Field | Contents |
|---|---|
| `outcome`, `error` | How the run ended, such as `Succeeded` or `GateFailed`, and the reason when it stopped early |
| `iterations` | Every attempt: each gate's verdict and time, the blocking issues left, tokens, and tool calls |
| `tokens`, `costUsd`, `durationMs` | Totals for the run. `costUsd` is left out when the price is unknown |
| `files`, `resources` | What was generated, with a count per resource type |
| `prompt`, `assumptions` | The request, and the choices the agents made for you |
| `existing` | What was already in the directory, and findings left there for you to fix |
| `profile`, `security`, `models`, `tools`, `toolVersion`, `schemaVersion` | What you need to repeat the run |

## Commands

| Command | What it does |
|---|---|
| `generate "<request>"` | Generate or extend a configuration through the gates. |
| `generate --fix <id>` | Fix one finding from the last `analyse`, such as `F2`, touching only its resource. |
| `analyse ["<question>"]` | Run the gates in report mode on existing Terraform and explain the findings. Writes no Terraform; findings get ids `F1`, `F2`… and a content hash. |
| `init` | Read existing Terraform and prepare `.iacagent/`, without calling a model. `--reset` discards the recorded choices. |
| `review --plan <file>` | Explain a plan (`terraform show -json` output) and the Checkov findings in its source (`--source` overrides that directory), using the cheap model. Secrets are redacted first. |
| `doctor` | Check the tools and model access, printing a fix for each problem; exits `20` when Terraform, Checkov or model access is missing. One short paid call tests function calling (advisory; set `IACAGENT_MODEL_STRONG` to probe another model). |
| `bench --suite <file>` | Run a benchmark suite and write `results.csv`; `--resume <folder>` continues one. See [benchmarks/README.md](benchmarks/README.md). |

## Configuration

Command flags override environment variables, which override `iacagent.json` in the directory you run the command from.

| Flag | Environment variable | Meaning |
|---|---|---|
| `--profile` | `IACAGENT_PROFILE` | `solo`, `trio`, or `full`. Default `full`. |
| `--out` | `IACAGENT_OUT` | Output directory. Default `./out`. |
| `--model-strong` | `IACAGENT_MODEL_STRONG` | Model for orchestrator, architect and developer. Default `deepseek/deepseek-v4.1-flash-1017`; required with `--endpoint`. |
| `--model-cheap` | `IACAGENT_MODEL_CHEAP` | Model for the reviewers. Falls back to the strong model. |
| `--endpoint` | `IACAGENT_ENDPOINT` | Local model server. Omit it to use OpenRouter. |
| `--max-retries` | `IACAGENT_MAX_RETRIES` | Repair limit. Uses the profile value, usually `3`, when omitted. |
| `--max-tokens` | `IACAGENT_MAX_TOKENS` | Token limit for the run. Uses the profile value when omitted. |
| `--security` | `IACAGENT_SECURITY` | Checkov policy: `baseline` or `strict`. Default `baseline`. |
| `--temperature` | `IACAGENT_TEMPERATURE` | From `0` to `2`, or `none`. Default `0.5`. |
| `--budget` | `IACAGENT_BUDGET` | Maximum estimated monthly cost in USD. Omit it to skip Infracost. |
| `--auto-approve` | `IACAGENT_AUTO_APPROVE` | Skip interactive questions. Without it the orchestrator may ask up to three rounds of follow-ups; Enter accepts a default. |
| `--tools` | `IACAGENT_TOOLS` | Let the developer call `check`, `resource_schema` and `read_project_file` while drafting. The gates still decide. |
| `--ungated` | `IACAGENT_UNGATED` | Run the gates for the record only and keep the first result (outcome `Emitted`). For benchmark control arms. |
| `--verbose` | `IACAGENT_VERBOSE` | Debug logs. |

`pricing` in `iacagent.json` is USD per one million tokens, keyed by the exact model id. It is used when the provider does not report a cost. A model missing from the table leaves `costUsd` out of `run.json`; a negative or missing rate is a configuration error.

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

### Exit codes

| Code | Meaning |
|---|---|
| `0` | Success (or a result emitted with `--ungated`) |
| `1` | Unexpected error or cancellation |
| `10` | Gates still failing after the allowed repairs |
| `11` | Estimated monthly cost over budget |
| `12` | A human decision is needed |
| `13` | Declined: the request is not AWS infrastructure |
| `20` | Configuration error or a missing prerequisite |

## Benchmark results

We compared one agent with teams of agents across three models in 108 runs; the results, statistics and data are in [benchmarks/README.md](benchmarks/README.md).

## Contributing

Known problems and ideas are in [BACKLOG.md](BACKLOG.md). The architecture and code rules are in [AGENTS.md](AGENTS.md).

## License

[MIT](LICENSE)
