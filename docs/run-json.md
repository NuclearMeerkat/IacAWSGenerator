# run.json

Every `iacagent generate` run writes `run.json` in the output directory, including failed runs.

```json
{
  "schemaVersion": 3,
  "runId": "guid",
  "startedAtUtc": "2026-10-26T13:00:00.000Z",
  "durationMs": 0,
  "profile": "trio",
  "prompt": "text",
  "security": "baseline",
  "models": { "strong": "id", "cheap": "id", "provider": "openrouter", "temperature": "0.2", "functionCalling": "off" },
  "toolVersion": "1.0.0+commit",
  "tools": { "terraform": "Terraform v1.16.6", "checkov": "3.3.30" },
  "tokens": { "input": 0, "output": 0, "decodeMs": 0 },
  "iterations": [
    { "index": 1, "gates": [ { "name": "validate", "passed": true, "issueCount": 1, "blockingCount": 0, "durationMs": 12 } ], "blockingIssues": 0, "advisoryIssues": 1, "tokens": { "input": 0, "output": 0, "decodeMs": 0 } }
  ],
  "files": [ "main.tf" ],
  "resources": { "count": 1, "types": { "aws_s3_bucket": 1 } },
  "assumptions": [ "text" ],
  "outcome": "Succeeded",
  "error": null
}
```

| Field | Meaning |
|---|---|
| schemaVersion | Always `3` for this document. |
| runId | A new GUID for the run. |
| startedAtUtc | UTC start time in ISO-8601. |
| durationMs | Elapsed time until `run.json` is written. |
| profile | The profile name that was requested. |
| prompt | The user prompt, with secrets redacted. |
| security | `baseline` or `strict`. `baseline` blocks only the host's short check list. |
| models.strong | Strong-tier model id from configuration. Empty when unset. |
| models.cheap | Cheap-tier model id that the run used. When the cheap id is unset, this is the strong model id. |
| models.provider | `openrouter` when no endpoint is set. `local` when `--endpoint` or `IACAGENT_ENDPOINT` is set. |
| models.temperature | The temperature sent to the model, or `none` when no temperature is sent. |
| models.functionCalling | What this run observed. `off`: the arm had no tools. `used`: at least one tool call reached the host. `unused`: tools were offered and the model called none, so the row measures the model's tool use, not the architecture. Read from the run, not from the model's name. |
| toolVersion | The CLI informational version, including the git commit when the SDK supplies it. |
| tools | Terraform and Checkov versions read once per run. Empty when the tool is missing. |
| tokens | Sum of iteration tokens. `decodeMs` is the time from the first reasoning or content chunk of each model call to the end of that stream, summed. The wait before the first chunk is not included. |
| iterations | One entry per agent-and-gate pass. `issueCount` is every finding. `blockingCount` is the findings that can fail the gate. `blockingIssues` and `advisoryIssues` are the totals for that pass. `toolCalls` records how many times each checker the agent could run actually ran, and is absent when tools were off, so a model that ignored every tool it was offered is distinguishable from a run that was offered none. `toolMs` is the wall-clock time those calls took, omitted when zero. `toolLog` lists each call in order: `tool`, `input` (file names and sizes for `check`, never file content; the question for `resource_schema`; the path for `read_project_file`), the first 600 characters of `answer`, and `ran` (false when refused or answered from an identical earlier call). `developerFailure` says why the developer's answer could not be used and quotes its reply and the format retry: whole when short, otherwise the first and last 300 characters and the length. Both are redacted, and both are absent when there is nothing to record. `blocking` lists the attempt's blocking issues: `gate`, `file`, `line` (when known), `rule`, and `message` (redacted, at most 300 characters); advisory issues are left out, and the field is absent when nothing blocked. |
| files | Relative paths written by this run. The next run into the same output directory deletes only these paths. |
| resources | Top-level `resource` and `module` blocks in the final `.tf` files. Commented-out blocks, `data` blocks, and text inside strings or heredocs are not counted. A `/*` inside a quoted string, including an ARN glob, is not a comment. A `module` block counts as the type `module`. |
| assumptions | Notes collected from agents. |
| existing | What the directory already held before the run, and what was left to its owner: `files`, `resources`, `named`, and `notOurs`, the blocking findings that were reported rather than repaired because they are in files this run did not write. Absent for a run that started from an empty directory. |
| outcome | `Succeeded`, `GateFailed`, `BudgetExceeded`, `NeedsHuman`, `Declined`, `ConfigError`, `Error`, or `Cancelled`. `Declined` means the request was not AWS infrastructure: the orchestrator said so in one sentence, which is in `error`, and no gate ran. `BudgetExceeded` means the Infracost estimate is above `--budget`. A token limit stops as `GateFailed` unless every remaining issue is that budget rule. `Error` and `Cancelled` are written when the run throws or the caller cancels, and the exception still propagates. The readable explanation of a gate stop is in `escalation.md`. |
| costUsd | USD for the run. A provider `cost` count wins when the chat client supplies one. Otherwise each call is priced from the `pricing` table in `iacagent.json` for that model id. Omitted when the provider sends no cost and the model has no price. |
| error | First line of the exception message when the outcome is `Error` or `Cancelled`. Omitted otherwise. Secrets are redacted. |

Secret values are not written. The OpenRouter API key is read only from `OPENROUTER_API_KEY` and is not a field in this file.
