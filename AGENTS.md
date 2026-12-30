# AGENTS.md — IacAgent

Instructions for the AI coding assistant working on this repository. Read this whole file before writing code. Follow it literally. When something is unclear or missing, ask the user instead of guessing.

Known problems and planned work are in `BACKLOG.md`. Do not start an item without asking.

---

## 1. What we are building

`IacAgent` is an open-source .NET 10 command-line tool that generates AWS infrastructure code (Terraform) from a text prompt using LLM agents, and only accepts the result if fixed, deterministic checks ("gates") pass.

Core idea: **the LLM proposes, the gates decide.** Agents write and repair code. Gates (formatting, validation, security scan, cost check) are ordinary tools that no agent setup can skip.

The tool records data about every run (`run.json`) and has a benchmark runner (`bench`) that compares profiles, models, and temperatures. The question it answers: does a multi-agent setup produce better Terraform than a single agent, and at what cost in tokens, money, and time? "Better" means: passes the gates, has no blocking security findings, stays within budget, and does **not over-engineer** (no resources the prompt did not ask for). Results are in `benchmarks/README.md`.

### Decisions already made (do not change without asking)

| Topic | Decision |
|---|---|
| Language / platform | C# 14, .NET 10 |
| IaC tool | Terraform. OpenTofu is an optional extra later. |
| Cloud | AWS only. Do NOT build multi-cloud abstractions. |
| Model access | OpenRouter is the default provider. Local models (Ollama or any OpenAI-compatible server) also work. |
| LLM abstraction | `Microsoft.Extensions.AI` (`IChatClient`). Do NOT use Semantic Kernel. |
| Agent orchestration | Our own small orchestrator. Do NOT add an agent framework unless the user asks. |
| CLI | `System.CommandLine` + `Spectre.Console` |
| Tools used by gates | `terraform`, `checkov`, `infracost` (all free) |
| Safety | The tool never runs `terraform apply` or `terraform destroy`. |
| Security policy | Checkov findings are **blocking** or **advisory**. The host-owned policy decides, not Checkov's severity (free Checkov leaves severity empty). Levels: `baseline` (default, a short list of blocking checks) and `strict` (every failed check blocks except a skip list). See section 7. |
| Over-engineering | A blocking check must be fixable by changing an attribute of an existing resource. Checks that can only be fixed by adding infrastructure (VPC, KMS key, code signing, DLQ, X-Ray) are advisory under `baseline`. |
| Temperature | Configurable per run and recorded in `run.json`. Default `0.5`. It is also a benchmark variable. |

---

## 2. Hard rules

You MUST:

1. Keep agents and gates separate. Agents are pluggable; gates belong to the host and cannot be removed by any profile or user setting.
2. Return gate failures to the Developer agent as **structured errors** (file, line, rule id, message), never as a raw text dump. Send the Developer **only blocking issues**.
3. Put every external effect (running a process, calling a model, reading the environment) behind an interface so it can be faked in tests.
4. Write a unit test for every agent, gate, and parser you add or change. Agents are tested with a fake `IChatClient`.
5. Run `dotnet build`, `dotnet test`, and `dotnet format --verify-no-changes` after every change set and fix failures before moving on.
6. Keep each change small and finish it: working and tested before the next.
7. Read secrets only from environment variables. Redact them from prompts, logs, `run.json`, `escalation.md`, and `review.md`.
8. Verify NuGet package names and current stable versions before adding a dependency. Do not invent package names or versions.
9. Verify every Checkov check ID you put in code against the installed Checkov (`checkov --list --framework terraform`). Do not write check IDs from memory.

You MUST NOT:

1. Run or implement `terraform apply` / `terraform destroy`, or require real cloud credentials for any gate.
2. Add new dependencies (NuGet packages or external tools) without asking the user first. The packages in section 4 are pre-approved.
3. Create abstractions for clouds, IaC tools, or plugin systems beyond the interfaces in section 5 and the extension points in section 2A.
4. Pass whole Terraform projects between agents when a diff or the failing files are enough (see section 7).
5. Let the retry loop run without limits.
6. Rewrite or reformat files you were not asked to change.
7. Hard-code model names. They come from configuration. The one exception is the default, `RunSettings.DefaultModel`.
8. Let generated code weaken a gate. Inline `checkov:skip` comments written by a model do not suppress a blocking check.

---

## 2A. Clean code and extensibility

The architecture must be clean, easy to read, and easy to extend. Customization by a developer is a core feature of this project. Follow these rules in every file.

### The test for good architecture

**Extend by adding, not editing.** Adding a new agent, gate, model provider, profile, or redaction rule MUST be possible by writing one new class and one DI registration line, without editing `IacAgent.Host` or `IacAgent.Core`. If a new feature of one of these kinds forces you to edit the host, stop and tell the user: the design has a flaw to fix first.

### The only extension points

| Extension point | Interface | Where it lives | Registered how |
|---|---|---|---|
| Agent | `IAgent` | `Plugins.Agents` or a new plugin project | `services.AddSingleton<IAgent, MyAgent>()` or the plugin's `AddXxx` method |
| Gate | `IGate` | `Plugins.Gates` or a new plugin project | `services.AddSingleton<IGate, MyGate>()` |
| Profile | `IProfileDefinition` | any project | `services.AddSingleton<IProfileDefinition, MyProfile>()` |
| Model provider | `IModelRouter` | `Plugins.Models` | `AddXxx` method of that plugin |
| Redaction rule | `IRedactionRule` | `Core` interface, any project implements | `services.AddSingleton<IRedactionRule, MyRule>()` |

`ProfileCatalog` collects all registered `IProfileDefinition` instances by name. It never contains a hard-coded list of profiles.

### Plugin structure

1. Each plugin project exposes exactly one public entry point: an extension method `AddXxx(this IServiceCollection services, IConfiguration configuration)`. Everything else in the project is `internal` unless another project must use it.
2. `IacAgent.Cli` is the composition root: it calls the `AddXxx` methods. It is the only place that knows which plugins exist.
3. Plugin settings are strongly typed `XxxOptions` classes, bound from configuration and validated at startup (fail fast with exit code 20 and a clear message).

### Code rules

1. **Single responsibility.** One class, one reason to change. If you need "and" to describe a class, split it.
2. **Small methods.** A method usually fits on one screen (about 30 lines). Extract well-named helpers when it grows.
3. **Names reveal intent.** Full words, no abbreviations except well-known ones (`Id`, `Url`). Methods are verbs, types are nouns, booleans read as questions (`IsValid`, `HasIssues`).
4. **Comments explain why, not what.** Do not restate the code. Public types get short XML doc comments.
5. **Dependency injection only.** Constructor injection. No static mutable state, no service locator, no `new` for services that have an interface. No optional constructor parameters that exist only for tests.
6. **Immutability by default.** Use `record` types and `init` properties for data. Mutable state stays inside a class and is not shared.
7. **No magic values.** Constants, enums, or options instead of repeated strings and numbers (tool names, exit codes, file names, gate names).
8. **Expected failures are results, not exceptions.** A failed gate is a `GateResult`. Exceptions are for unexpected situations. Never swallow an exception silently. Always pass `CancellationToken` through async calls.
9. **Async all the way.** Never use `.Result` or `.Wait()`.
10. **Composition over inheritance.** Avoid base classes unless two or more real subclasses share real logic.
11. **Rule of three.** Do not extract a shared abstraction until the same code appears three times.
12. **`Core` has no logic.** Only interfaces, records, enums, and constants.
13. **Smallest public surface.** Default to `internal`; make something `public` only when another project needs it.
14. **Folders by feature,** not by technical type, inside each project (for example `Checkov/`, `Validate/`).

### Keep it simple: over-engineering is a defect

Over-engineering is as bad as messy code. Extensibility applies ONLY to the five extension points above. Everywhere else, choose the simplest design that works and is easy to read.

Before adding any new type, interface, layer, or setting, ask: "What gets worse or harder to read if I do not add this?" If the answer is "nothing", do not add it.

Do NOT:

- Add an interface with one implementation that is neither an extension point, a core interface (section 5), nor needed to fake something in tests.
- Add abstract base classes with one subclass, or generic classes with one concrete use.
- Add classes that only forward calls to another class.
- Add factories of factories, builders for simple objects, or layers "for later".
- Use design patterns for their own sake (Strategy, Visitor, Mediator, CQRS, event buses, repositories) unless the user asks for one.
- Add settings for things nobody asked to configure.
- Use reflection, assembly scanning, or other "magic" to register or find things. Register services explicitly.

### Easy to navigate

1. One public type per file; the file name equals the type name.
2. Predictable names that show the role: `CheckovGate`, `CheckovOutputParser`, `TrioProfile`, `CheckovOptions`.
3. Keep folders shallow: at most 3 levels inside a project.
4. No dumping-ground names: no `Utils`, `Helpers`, `Common`, `Manager`, or `Misc`.
5. Aim for files under about 300 lines. Split by responsibility when a file grows beyond that.
6. Entry methods read like a short summary of the steps, each step a well-named method.
7. Each plugin folder has a short `README.md` (5 to 10 lines): what the plugin does, its key types, and how to extend it.

### Tooling rules

- `Directory.Build.props`: `Nullable` enabled, `TreatWarningsAsErrors` true, latest analyzers.
- A committed `.editorconfig`; `dotnet format --verify-no-changes` must pass.
- Tests are named `Method_Scenario_ExpectedResult` and mirror the source folder structure.

### Extension recipes (keep these working and documented in README.md)

| To add... | Do this | Files you must NOT edit |
|---|---|---|
| A new agent | Implement `IAgent`, add its prompt file, register it | Host, Core |
| A new gate | Implement `IGate` with a unique `Order`, register it | Host, Core, other gates |
| A new profile | Implement `IProfileDefinition`, register it; select with `--profile <name>` | Host, Core, `ProfileCatalog` |
| A new model provider | Add a plugin project with an `AddXxx` method that registers an `IModelRouter` | Host, Core, other plugins |
| A new secret-redaction rule | Implement `IRedactionRule`, register it | Host, Core |

`RepairLoopTests.RunAsync_FakeProfileAndGate_RunThroughHost` proves these recipes work. Keep it passing.

---

## 3. Repository layout

```
src/
  IacAgent.Core/               interfaces, records, enums, constants; only Microsoft.Extensions.AI.Abstractions
  IacAgent.Host/               pipeline runner, repair loop, profile catalog, run recorder, doctor, plan review, redaction rules
  IacAgent.Plugins.Agents/     orchestrator, developer, security reviewer, solo, architect, FinOps agents + Prompts/*.md
  IacAgent.Plugins.Models/     OpenRouter, Ollama, and OpenAI-compatible model router
  IacAgent.Plugins.Terraform/  process runner
  IacAgent.Plugins.Gates/      Validate/ (fmt + init + validate), Checkov/, Infracost/
  IacAgent.Cli/                commands, settings loading, DI setup, console output
tests/
  IacAgent.Core.Tests/
  IacAgent.Host.Tests/
  IacAgent.Plugins.Agents.Tests/
  IacAgent.Plugins.Gates.Tests/
  fixtures/                    small Terraform projects
benchmarks/
  README.md                    results, method, and suite reference
  *.json                       suite files; tests load some of them
  results/                     data behind the published results, with example runs
AGENTS.md
BACKLOG.md                     known problems and ideas
README.md
```

Dependency direction: `Cli` → `Host` → `Core`; plugins → `Core`. `Core` depends on nothing of ours. Plugins never reference each other.

---

## 4. Pre-approved packages

Use the latest stable versions (verify on NuGet):

- `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Configuration`, `Microsoft.Extensions.Logging`, `Microsoft.Extensions.Options`
- `Microsoft.Extensions.AI` and `Microsoft.Extensions.AI.Abstractions`
- `Microsoft.Extensions.AI.OpenAI` (OpenRouter and any OpenAI-compatible endpoint, with a custom base URL)
- `OllamaSharp`
- `System.CommandLine`
- `Spectre.Console`
- Tests: `xunit` (currently 2.9.x), `Verify.Xunit` for snapshot tests

OpenRouter base URL: `https://openrouter.ai/api/v1`. API key from env var `OPENROUTER_API_KEY`.

---

## 5. Core contracts (as they are now)

`IacAgent.Core` contains these types. Update this list when one changes.

```csharp
public enum ModelTier { Strong, Cheap }
public enum AgentRole { Orchestrator, Advisor, Developer, Reviewer } // reviewers run after the gates pass

public interface IAgent
{
    string Name { get; }
    AgentRole Role { get; }
    Task<AgentResult> RunAsync(AgentContext context, CancellationToken ct);
}

public sealed record AgentContext(string Prompt, bool AutoApprove, string? RequirementsJson = null,
    Artifact? Artifact = null, IReadOnlyList<GateResult>? GateResults = null,
    IReadOnlyList<string>? OtherFiles = null, string? DesignNotes = null, string? Brief = null,
    ExistingConfiguration? Existing = null, IReadOnlyList<string>? Assumptions = null,
    CostBreakdown? Cost = null, IReadOnlyList<GateIssue>? Advisory = null, IAgentTools? Tools = null);

public sealed record AgentResult(IReadOnlyList<string> Assumptions, string? RequirementsJson = null,
    IReadOnlyList<GeneratedFile>? Files = null, string? Review = null, TokenCount? Tokens = null,
    bool Failed = false, string? FailureMessage = null, bool NeedsHuman = false, bool RequestsRevision = false,
    IReadOnlyDictionary<string, string>? Briefs = null, bool Declined = false);

public interface IGate
{
    string Name { get; }
    int Order { get; } // gates run in ascending order
    Task<GateResult> CheckAsync(Artifact artifact, CancellationToken ct);
}

public interface IModelRouter
{
    IChatClient GetClient(ModelTier tier);
    string GetModelId(ModelTier tier); // includes the strong-model fallback for the cheap tier
    ChatOptions CreateChatOptions(); // temperature is null when the run sends none
    decimal? EstimateCostUsd(string modelId, int inputTokens, int outputTokens); // null = no price
}

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> args, string workingDirectory, CancellationToken ct);
}

public interface IRunRecorder
{
    void RecordIteration(IterationRecord record);
    Task WriteAsync(string outputDirectory, RunOutcome outcome, CancellationToken ct);
}

public interface IAgentTools // the host implements it; tools answer questions, gates decide
{
    IReadOnlyDictionary<string, int> Calls { get; }
    long ElapsedMs { get; }
    IReadOnlyList<ToolCallRecord> Log { get; }
    IReadOnlyList<string> Available { get; }
    ToolPolicy Policy { get; }
    Task<ToolResult> CheckAsync(IReadOnlyList<GeneratedFile> draft, CancellationToken ct);
    Task<ToolResult> ResourceSchemaAsync(string resourceType, string? attribute, CancellationToken ct);
    Task<ToolResult> ReadProjectFileAsync(string relativePath, CancellationToken ct);
}

public interface IUserInteraction { Task<string?> AskAsync(string question, CancellationToken ct); } // null = must not prompt
public interface IProfileDefinition { string Name { get; } PipelineProfile Build(IServiceProvider services); }
public interface IRedactionRule { string Redact(string text); }

public sealed record Artifact(string Directory, IReadOnlyList<GeneratedFile> Files);
public sealed record GeneratedFile(string RelativePath, string Content);
public sealed record ExistingConfiguration(IReadOnlyList<string> Files, IReadOnlyList<string> Resources, IReadOnlyList<string> Named);
public sealed record CostLine(string Address, decimal MonthlyUsd);
public sealed record CostBreakdown(decimal? MonthlyUsd, IReadOnlyList<CostLine> Lines, IReadOnlyList<string> UnpricedTypes);
public sealed record GateIssue(string File, int? Line, string RuleId, string Severity, string Message, bool IsBlocking = true, bool IsSuppressed = false);
public sealed record GateResult(string GateName, bool Passed, IReadOnlyList<GateIssue> Issues);
public sealed record GateSummary(string Name, bool Passed, int IssueCount, int BlockingCount, long DurationMs = 0);
public sealed record IterationRecord(int Index, IReadOnlyList<GateSummary> Gates, TokenCount Tokens,
    IReadOnlyDictionary<string, int>? ToolCalls = null, long ToolMs = 0, IReadOnlyList<ToolCallRecord>? ToolLog = null,
    string? DeveloperFailure = null, IReadOnlyList<GateResult>? Results = null);
public sealed record TokenCount(int Input, int Output, decimal? CostUsd = null, long DecodeMs = 0);
public sealed record ToolCallRecord(string Tool, string Input, string Answer, bool Ran);
public sealed record ToolResult(string Text, bool Ran);
public sealed record ToolLimit(string Tool, int MaxCalls);
public sealed record ToolPolicy(IReadOnlyList<ToolLimit> Limits, int MaxTotalMs);
public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);
public sealed record LoopPolicy(int MaxRepairIterations = 3, int? MaxTotalTokens = null);
public sealed record PipelineProfile(string Name, IReadOnlyList<IAgent> Agents, LoopPolicy Loop); // gates are NOT part of the profile
public enum RunOutcome { Succeeded, Emitted, Declined, GateFailed, BudgetExceeded, NeedsHuman, ConfigError, Error, Cancelled }
public static class KnownGateRules { public const string BudgetExceeded = "budget-exceeded"; }
public static class KnownGates { /* Validate, Checkov, Infracost, Orchestrator, Developer */ }
```

Gates are registered with DI as `IEnumerable<IGate>` and executed by the host. A profile cannot add, remove, or reorder them.

---

## 6. CLI

Executable name: `iacagent`.

| Command | Behavior |
|---|---|
| `generate "<prompt>"` | Runs the profile pipeline and writes Terraform files to `--out` (default `./out`). `--fix <id>` acts on one finding from the last `analyse`. |
| `analyse ["<question>"]` | Runs the gates in report mode on existing Terraform and explains the findings. Has no developer agent, so it cannot write Terraform. |
| `init` | Reads existing Terraform and prepares `.iacagent/`. Calls no model. |
| `review --plan <file> [--source <dir>]` | Reads `terraform show -json` output, redacts secrets, runs Checkov on the source, asks the cheap model to explain the findings. |
| `doctor` | Checks the tools, the API key, and the model endpoint, and prints a fix for each problem. Makes one short paid call to check that the strong model calls tools. |
| `bench --suite <file> [--resume <folder>]` | Runs a benchmark suite and writes one CSV row per run. |

The flags, environment variables, and exit codes are listed in `README.md`. When you change one, update `README.md` in the same change.

Ollama is detected when the endpoint port is `11434` or the host name contains `ollama` (`ModelRouter.IsOllama`).

Configuration precedence: CLI flags > environment variables (`IACAGENT_*`) > `iacagent.json` in the current directory. The API key is read only from `OPENROUTER_API_KEY`.

Interactive questions (Spectre.Console prompts) MUST be skipped when `--auto-approve` is set or when input is not a terminal.

---

## 7. How the pipeline works

### Flow for `generate`

1. Load config and select the profile.
2. **Orchestrator** agents turn the prompt into structured requirements (JSON). They may ask clarifying questions unless `--auto-approve` is set or input is not a terminal. Each answer is sent back, and the model rewrites the requirements. An answer that asks for advice gets at most three sentences and one confirming question. The dialogue stops when nothing is open, every answer in a round is empty, prompting is impossible, or after 3 follow-up rounds. The last round tells the model to choose defaults. If an orchestrator fails, the run stops with `GateFailed` and `escalation.md`.
3. **Advisor** agents (full profile: Architect) add design notes once.
4. **Developer** produces Terraform files as JSON: `{"files":[{"path":"main.tf","content":"..."}]}`. Parse strictly; if the JSON is invalid, ask the model once to fix the format, then fail the iteration.
5. Files are written to the working directory. On a repair, returned files are merged over the previous set by path.
6. The host runs all gates in `Order`:
   1. `validate` (10): `terraform fmt -recursive` (rewrites the files, so formatting never costs a repair), `terraform init -backend=false -input=false`, `terraform validate -json`
   2. `checkov` (20): `checkov -d . --framework terraform -o json --quiet`
   3. `infracost` (30): only when `--budget` is set; compares the monthly estimate with the budget
7. If every gate passes, the **Reviewer** agents (trio: SecurityReviewer; full: also FinOps) write `review.md`. They do not decide pass or fail. They may request one revision; a revision that fails a gate is discarded.
8. If a gate fails and iterations remain, send the Developer **only**: the blocking issues and the content of the files that contain them. Then go to step 5.
9. Stop when: gates pass, the repair limit is reached, the same set of blocking issues appears twice in a row, or the token limit is hit. On stop without success, write `escalation.md` listing the remaining issues and the last attempt.
10. Always write `run.json`, also when an exception or cancellation ends the run.

### Security policy

- Checkov always scans everything. Every failed check is returned as a `GateIssue`. The policy marks each issue `IsBlocking` true or false.
- `baseline` (default): an issue blocks only if its check ID is in `CheckovOptions.BlockingChecks`. The default list contains only checks that are a clear security hole **and** can be fixed by changing an attribute of an existing resource: admin ports (SSH, RDP, database ports) open to `0.0.0.0/0`, IAM policies with `*:*`, public S3 ACLs or policies, unencrypted storage where encryption is a flag, publicly accessible databases.
- `strict`: every failed check blocks unless its ID is in `CheckovOptions.StrictSkipChecks`.
- A check that Checkov reports in `skipped_checks` (an inline `checkov:skip` comment) is treated as failed and blocking if the policy would block it.
- Advisory issues go to the Reviewer and `review.md`. They are never sent to the Developer and never change the outcome.

### Profiles

| Profile | Agents |
|---|---|
| `solo` | One Developer agent with a combined prompt (requirements and security hints) |
| `trio` | Orchestrator, Developer, SecurityReviewer |
| `full` | Orchestrator, Architect, Developer, then SecurityReviewer and FinOps explainer as reviewers (default) |

Each profile is an `IProfileDefinition` class. `ProfileCatalog` finds registered definitions by name.

### Model tiers

- `Strong`: Orchestrator, Developer, Solo, Architect.
- `Cheap`: SecurityReviewer, FinOps, plan review. Falls back to the strong model when unset.

### Context rules (important for cost)

- Pass the Developer the full requirements JSON and, on repairs, only the failing files, the blocking issues, and a short list of the other files and the resources they declare.
- Never send `*.tfstate` files or secret values to a model. Redaction runs before every model call that includes file content.

### Agent prompts

- One markdown file per agent under `IacAgent.Plugins.Agents/Prompts/`, embedded as a resource.
- Each prompt states: role, input format, exact output format, and a short list of Terraform-for-AWS rules (least-privilege IAM, no `0.0.0.0/0` on admin ports, encryption on where it is a flag, tags on resources, pinned provider versions, no resources the requirements do not name).
- Keep prompts short and specific. No API keys, model names, or tool paths in prompts.

### run.json

Written to the output directory on every run. `RunDocuments.cs` defines it; `README.md` summarises it for users. The current `schemaVersion` is `3`.

---

## 8. Testing rules

- **Agents:** tested with a fake `IChatClient` that returns scripted responses. No network, no API key. One test class per agent.
- **Gates:** tested with a fake `IProcessRunner` and saved tool outputs. Tests that need the real `terraform` or `checkov` binary are marked `[Trait("Category","Integration")]` and skipped when the binary is missing. With xunit 2.9 use a small `FactAttribute` subclass that sets `Skip` in its constructor when the tool is not on `PATH`.
- **Parsers:** `terraform validate -json`, Checkov JSON, and Infracost JSON each have their own test class using saved sample outputs under a `Samples/` folder in the test project.
- **Host:** tested with fake agents and fake gates: retry limit, repeated-issue stop, token limit, escalation file, `run.json` content, error handling.
- **Snapshots:** use `Verify` for the `run.json` shape and generated file lists.
- **Fixtures:** `tests/fixtures/` has `valid/`, `invalid-syntax/`, and `insecure/` projects.
- A change is not done until `dotnet build`, `dotnet test`, and `dotnet format --verify-no-changes` pass.

---

## 9. Working on a change

- Before a larger change, write a short plan (3 to 7 lines) in the chat.
- Reread your diff and remove anything not needed.
- Commit messages start with `fix:`, `feat:`, `refactor:`, `test:`, or `docs:`.
- When you change `run.json`, update the summary in `README.md` in the same change.
- When you finish a backlog item, remove it from `BACKLOG.md`. Add new problems there, not in code comments.
- Use `System.Text.Json` source-generated contexts for our own types (`RunJsonContext`).
- Do not add a retry library for model calls. The OpenAI client already retries transient HTTP errors.
- Trivy findings never reach the developer agent. Trivy is kept apart so it can score a result independently.
- Every task in a benchmark suite with a budget needs Infracost to be logged in.
