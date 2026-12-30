# Backlog

Known problems and ideas, most important first within each group. Each item names the file it concerns.

## Result quality

- **Handler code can be an empty stub.** A run can pass every gate with a Lambda that only returns `OK`; 27 of Gemini's 36 benchmark runs did. The prompts in `src/IacAgent.Plugins.Agents/Prompts/` ask for small handlers and say this is "not a programming tool", while users describe behaviour they expect. Decide whether handler code is in scope, then make the prompts say so and warn when a handler is a stub.
- **Deprecation warnings block a run.** The validate gate treats a Terraform warning like an error (`Validate/TerraformValidateOutputParser.cs`). Decide whether a warning should only be advisory.
- **Generated APIs often have no authentication or input validation.** The reviewer could point this out, or the orchestrator could ask.
- **No review before the gates.** Reviewers only see a result that already passed (`Pipeline/PostGateReview.cs`), so they cannot help one that does not validate. An early critic could request a revision, never approve one.
- **Models often write one large file.** A repair sends only the failing files, but with a single `main.tf` that is everything. The example in `Prompts/Developer.md` shows only `main.tf`; asking for several files would make repairs cheaper.

## Using the tool

- **A local endpoint without a model fails late.** With `--endpoint` and no `--model-strong`, the run starts and then stops. Check it at startup and exit with `20`, and let `doctor` report it.
- **Settings are read only from the current folder.** An installed `iacagent` run elsewhere does not see `iacagent.json`, including its price table (`Cli/SettingsLoader.cs`). A per-user settings file would fix it.
- **A wanted replacement cannot be approved.** Any plan that destroys or replaces an existing resource is blocked (`Pipeline/OwnershipGuard.cs`), even when the user asked for it. An interactive run could ask.
- **Not published.** Installing means building the package from source. Publish it to NuGet, and offer downloads that do not need the .NET SDK.

## Benchmark

- **Changing existing Terraform is not measured.** The main suite always starts from an empty directory. `separating-suite.json` has one such task, but no published results.
- **Resume never retries a failed run.** A timed-out run writes `run.json`, so `--resume` skips it (`Benchmark/BenchmarkCommand.cs`). A `--redo-failed` flag would fix it.
- **Load pricing knows seven resource types.** A design with CloudFront, a NAT gateway, SNS, Cognito, Step Functions or Kinesis gets no `monthlyLoadUsd` (`Benchmark/InfracostUsage.cs`).

## Code

- **Tools are granted by agent name.** `Tools/RoleTools.cs` matches `"security-reviewer"` as text, so renaming the agent silently removes its tools.
- **`generate` depends on the `Benchmark` namespace.** `RepairLoop.cs` uses `InfracostUsage`, and `PostGateReview.cs` uses `TrivyAdvisory`. Both belong in a shared folder.
- **Comments that read like a diary.** Several refer to runs on specific dates, for example in `ToolPolicy.cs`, `GateRunner.cs` and `PlanCheck.cs`. Keep the reason, drop the date.
- **Long files.** `RepairLoop.cs`, `OrchestratorAgent.cs` and `BenchmarkSuite.cs` are close to 400 lines, against a guideline of about 300.
