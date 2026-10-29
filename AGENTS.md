# Agent Guidelines

Instructions for all AI agents (GitHub Copilot, Claude, Cursor, etc.) working on this repository.

---

## Documentation Maintenance (MANDATORY)

When making changes to this codebase, **you MUST keep the documentation up to date**. This is not optional.

### Rules

1. **README.md is the landing page.** It stays focused on introduction, features, installation, quick start, and links to detailed docs. Detailed user-facing documentation lives in `docs/` — update the appropriate file there, not the README.

2. **What requires a docs update:**
   - Adding, removing, or renaming public classes, interfaces, or methods
   - Adding or removing NuGet dependencies
   - Adding new Organization Request fakes
   - Changing configuration/environment variables
   - Modifying the builder APIs or fluent extensions
   - Adding new folders or restructuring the project
   - Changing build/test commands or CI/CD workflows
   - Adding new features or capabilities

   **Where to put it:**
   - Command changes → `docs/reference/commands/<branch>.md`
   - Configuration/environment variable changes → `docs/reference/configuration.md`
   - New features or capabilities → `docs/guides/` or `docs/reference/commands/`
   - Architecture/structure changes → `docs/concepts/` or `docs/development/`
   - Restructuring the project → `docs/development/repository-layout.md`
   - Build/test or CI/CD changes → `docs/development/build-and-test.md` or `docs/guides/ci-cd.md`

3. **Major-version migration guides:** Every user-affecting breaking change in a major release
   must be documented in the corresponding `docs/guides/migrations/<from>-to-<to>.md` guide (for example,
   `2.x-to-3.x.md`). The README links to the migration guides directory near the beginning.
   Internal-only breaking changes do not require migration guidance.

   Migration guides are **user-facing only**. In this repository, "user" means a **CLI user** —
   someone invoking `dgtp` from the command line. Programmatic consumers of the shipped libraries
   are out of scope and must not be documented in migration guides.

   **Belongs in a migration guide:**
   - Removed, renamed, or moved commands, branches, options, aliases, and exit codes, with the 3.x replacement
   - Configuration files, JSON schemas, and transfer/manifest file formats (old format → new format, with migration steps)
   - Environment variables and global configuration changes
   - Behavior changes with side effects on Dataverse data or local files (e.g. a new default that writes)
   - Every entry must be concise and actionable: state **what changed** and **what the user must do or
     consider when upgrading**

   **Does NOT belong in a migration guide:**
   - Assembly, module, namespace, or .NET type/member names (internal or public)
   - Architecture, implementation details, or library API changes
   - Test results, verification notes, or dev/reviewer remarks (e.g. "not verified", "in this checkout")
   - Anything a CLI user cannot act on

   Internal details worth keeping belong in the release notes, `docs/architecture/`, or an ADR —
   never in the migration guide. Link from a migration guide to `docs/reference/...`, `schemas/...`,
   and `docs/guides/...` using correct relative paths; do not link to README anchors for detailed
   content (README is the landing page only, see rule 1).

4. **What does NOT require a docs update:**
   - Internal refactoring that doesn't change the public API
   - Bug fixes that don't change behavior or usage
   - Test-only changes
   - Code style / formatting changes

5. **CHANGELOG.md is auto-generated** by semantic-release. Do NOT edit it manually.

6. **`baseline.sarif.json` is maintained by Qodana.** Do NOT edit it manually. If Qodana reports new findings, fix the code — never suppress findings by modifying the baseline file.

7. **Keep documentation in English.** All documentation in this repository is written in English.

### Documentation Style

- Use concise, technical language
- Include code examples for new public APIs
- Keep the table of contents in sync with the actual sections
- Use tables for listing related items (request fakes, config vars, etc.)
- Architecture diagrams use Mermaid (renders on GitHub and most markdown viewers)

---

## Fixing Qodana Issues (MANDATORY before merge)

Qodana runs on every PR. New findings (not in `baseline.sarif.json`) block the merge.

### Workflow

1. **Obtain Qodana SARIF** from the user or CI; downloading the relevant CI artifact is always allowed.

2. **Identify new-only findings** by filtering on `baselineState == "new"` in the SARIF — Qodana sets this authoritatively against the repo baseline. Do not diff fingerprints manually.

3. **Fix the code** — see rule patterns below.

4. **Never edit `baseline.sarif.json` manually.** The baseline is maintained by Qodana. Suppressing findings by modifying the baseline file is prohibited.

5. **Verify** with `dotnet build` — ensure 0 errors before committing.

### Common Fix Patterns

| Rule | Fix |
|------|-----|
| `CA1062` | Add `ArgumentNullException.ThrowIfNull(param);` at top of method |
| `AutoPropertyCanBeMadeGetOnly.Global` | Add `// ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global` or suppress at class level if many properties are affected |
| `UnusedMember.Global` | Add `// ReSharper disable once UnusedMember.Global` above the member (test helpers, builder methods used indirectly) |
| `MergeIntoPattern` | Convert `if (x.A && x.B != null)` to `if (x is { A: true, B: not null })` |
| `BadControlBracesIndent` | Fix indentation of the flagged line to align with the surrounding block |
| `CA1056` / `S3996` | Change property type to `Uri`, or suppress with `#pragma warning disable CA1056, S3996` + comment if the property is a CLI argument (must stay `string`) |
| `S2302` | Replace string literal `"param"` with `nameof(param)` in `ArgumentException`/`ThrowIfNullOrWhiteSpace` calls |
| `S1135` | Resolve or remove the `TODO` comment; if deferring is intentional, create a GitHub issue and delete the comment from code |

### Suppression Policy

- **Prefer fixing** over suppressing.
- **ReSharper inline comments** (`// ReSharper disable once …`) are acceptable for false positives in test helpers and DI-registered types that ReSharper cannot see are used.
- **`#pragma warning disable`** is acceptable when a rule conflicts with a framework constraint (e.g., CLI argument properties must be `string`, not `Uri`). Always include a brief comment explaining why.
- **Never suppress by editing `baseline.sarif.json`.**

---

## Code Conventions

- **Language:** C# with latest LangVersion, nullable enabled, implicit usings
- **Target Framework:** net10.0
- **Naming:** Follow standard .NET naming conventions (PascalCase for public members)
- **File naming:** Each `.cs` file must contain exactly one top-level type, and the file name must match the type name (e.g. `MyService.cs` → `class MyService`). When renaming a type, rename the file too.
- **Licensing header:** All source files start with `// SPDX-FileCopyrightText: DIGITALL Nature` and `// SPDX-License-Identifier: MS-RL`
- **Generated code:** Model classes in `src/dgt.power.common/DotNet/` are auto-generated by `dgtp` and intentionally have no SPDX headers — they mirror the Dataverse entity model and are not DIGITALL's original work
- **I/O-free construction:** Constructors and field initializers must not perform I/O (network, disk, authentication) and must never block on tasks (`GetAwaiter().GetResult()`, `.Result`, `.Wait()`). Acquire resources inside async methods, e.g. `await connection.GetServiceAsync()`. Analyzer `VSTHRD002` flags synchronous waits in `src/`; it only covers blocking, not I/O, so review constructors for the rest.
- **Tests:** Use TUnit framework with TUnit.Assertions and TUnit.Mocks

### Command Conventions (MANDATORY for command changes)

Commands derive from `PowerCommand<TSettings>` and implement `RunAsync`. The base class owns only the telemetry span and the end console line; everything else is injected explicitly.

- Request `IDataverseConnection` in the constructor and acquire the service inside `RunAsync` with `var service = await connection.GetServiceAsync();`, after validation that needs no Dataverse. Commands that never touch Dataverse do not request it, so they never authenticate.
- Complete initial connection acquisition before starting any Dataverse work `Status`, `Progress`, or `Live` display, including when downstream services use the connection. Acquisition does not start a display, but authentication can require interaction. Keep confirmation prompts outside work displays.
- Prefer `IOrganizationServiceAsync2` (`ExecuteAsync`, `RetrieveMultipleAsync`) for new code. Existing synchronous code may receive the same instance via `(IOrganizationService)service`; do not rewrite it unrelated to your change.
- Request `IConfigResolver` only in commands that read config files. Write user-facing messages to the injected `IAnsiConsole`.

```csharp
protected override async Task<bool> RunAsync(TVerb args, CancellationToken cancellationToken)
{
    var service = await connection.GetServiceAsync();
    var response = await service.ExecuteAsync(new RetrieveMultipleRequest { Query = query }, cancellationToken);
    // ...
    return true;
}
```

### JSON Schema Maintenance (MANDATORY for Config changes)

When **modifying any configuration model class** that has a corresponding JSON schema in `schemas/`, **you MUST update the matching JSON schema file** in the same PR.

#### Rules

1. **Schema files live in `schemas/`** and are organized by module and version, e.g.:
   - `schemas/codegeneration/v1/schema.json` — V1 legacy config
   - `schemas/codegeneration/v2/dotnet.schema.json` — V2 .NET config
   - `schemas/codegeneration/v2/typescript.schema.json` — V2 TypeScript config
   - `schemas/push/schema.json`, `schemas/maintenance/…`

2. **What requires a schema update:**
   - Adding, removing, or renaming a config property
   - Changing a property type (e.g. `int` → `int?`, `bool` → `string`)
   - Changing a default value
   - Adding or removing enum values
   - Adding or modifying nested objects / `$defs`
   - Changing validation constraints (required fields, allowed values, patterns)

3. **Keep schema and C# model in sync.** Property names in the schema use camelCase (JSON convention) matching the serialized output of the C# model.

4. **Versioning:** Breaking schema changes (removing properties, changing types in incompatible ways, renaming properties) require a new schema version folder (e.g. `v3/`). Additive changes (new optional properties, relaxing constraints) can be made in-place within the current version.

5. **Validate after changes.** Ensure existing sample/test config files still validate against the updated schema.

---

## Commit Messages

This project uses [Conventional Commits](https://www.conventionalcommits.org/) enforced by commitlint + Husky.

### Format

```
<type>(<scope>): <short description>

[optional body]

[optional footer(s)]
```

### Types

| Type | When to use | Version bump |
|------|-------------|--------------|
| `feat` | New feature or capability | minor |
| `fix` | Bug fix | patch |
| `docs` | Documentation only | none |
| `refactor` | Code change that neither fixes a bug nor adds a feature | none |
| `perf` | Performance improvement | patch |
| `test` | Adding or updating tests only | none |
| `chore` | Tooling, CI, dependencies, config | none |
| `style` | Formatting, white-space, etc. (no logic change) | none |

### Rules

- **Subject line:** imperative mood, lowercase, no period at end, max 100 chars
- **Breaking changes:** Add `!` after type/scope (e.g. `feat!: remove deprecated API`) or add `BREAKING CHANGE:` footer
- **Scope:** optional, use the affected component (e.g. `feat(query): add fiscal year grouping`)

### Examples

```
feat: add BulkUpsert organization request fake
fix(query): correct paging cookie generation for empty results
docs: update README with relationship management section
refactor: extract condition parsing into dedicated class
test: add coverage for FetchXml aggregate queries
chore: bump Microsoft.PowerPlatform.Dataverse.Client to 1.2.10
feat!: remove deprecated ModelAssemblies property
```

---

## Testing (MANDATORY)

Every code change that modifies behavior **must** be accompanied by tests.

### Rules

1. **New features:** Write tests that cover the happy path and relevant edge cases.
2. **Bug fixes:** Write a test that reproduces the bug before fixing it (test-first when feasible).
3. **Refactoring:** Ensure existing tests still pass. Add tests if coverage gaps are discovered.
4. **Deleted functionality:** Remove or update tests that cover the removed code.

### Test Location

- Tests live in `tests/dgt.power.*.tests/` — one project per source module, e.g.:
  - `tests/dgt.power.maintenance.tests/`
  - `tests/dgt.power.export.tests/`
  - `tests/dgt.power.import.tests/`
  - `tests/dgt.power.codegeneration.tests/`
  - `tests/dgt.power.connection.tests/`
  - `tests/dgt.power.telemetry.tests/`
  - `tests/dgt.power.tests/` (shared test helpers / base classes)
- Mirror the source folder structure within each test project (e.g. `Logic/` tests go in `tests/dgt.power.<module>.tests/`)
- Test class naming: `<ClassUnderTest>Tests.cs`

### Test Style

```csharp
[Test]
public async Task MethodName_Scenario_ExpectedResult()
{
    // Arrange
    // Act
    // Assert
}
```

### CLI Command-Tree & Settings-Parsing Tests (MANDATORY when changing commands)

The dgtp command tree is registered in `src/dgt.power/CommandTree.cs` and covered by two test
layers in `tests/dgt.power.cli.tests/`, independent from the business-logic tests in
`CommandTestContext`:

- `CommandTreeTests.cs` — structural wiring test (`CommandTree.Register` + `ValidateExamples()`
  must build without throwing) and a data-driven smoke test over every top-level branch/command
  path (via `CommandAppTester`).
- `SettingsParsingTests.cs` — one test per distinct `CommandSettings` type, verifying that CLI
  arguments (positional arguments, options, aliases, comma-separated lists, defaults) are parsed
  correctly, using the dependency-free `NoOpCommand<TSettings>` test double.

**When you add, remove, or rename a top-level command/branch in `CommandTree.cs`**, add/update the
corresponding case in `CommandTreeTests.cs`.

**When you add a new `CommandSettings` subclass, or change `[CommandArgument]`/`[CommandOption]`
attributes (name, alias, position, default value) on an existing one**, add/update the
corresponding test in `SettingsParsingTests.cs`. Reuse an existing settings type's test if the new
command shares that settings class — do not duplicate tests per command.

---

## Build & Test Commands

```bash
dotnet restore              # Restore dependencies (uses lock files)
dotnet build                # Build the solution
dotnet test                 # Run all tests
dotnet test --project tests/dgt.power.<module>.tests/dgt.power.<module>.tests.csproj  # Run single module
dotnet test --project tests/dgt.power.<module>.tests/dgt.power.<module>.tests.csproj --treenode-filter "/<assembly>/<namespace>/<Class>/<Method>"  # Run specific test
```

---

## RTK — Token-Optimized CLI

**rtk** is a CLI proxy that filters and compresses command outputs, saving 60-90% tokens.

**Always prefix shell commands with `rtk`** when available. It passes through unchanged if no filter exists — always safe to use.

```bash
rtk git status              # Compact status
rtk git diff                # Compact diff
rtk dotnet build            # Filtered build output
rtk dotnet test             # Failures only
```

Even in command chains:
```bash
rtk git add . && rtk git commit -m "msg" && rtk git push
```

---

## Spec-Driven Changes (OpenSpec)

OpenSpec is the source of truth for current, user-relevant capability requirements and significant change proposals. The repository-local CLI is installed with pnpm; always run it as `pnpm exec openspec ...`, never assume a global installation.

### When a proposal is required

Create and review an OpenSpec change for:

- Public CLI/API behavior or compatibility changes
- Configuration format or JSON schema changes
- Architecture or module-boundary changes
- Behavior changes that cross capabilities or affect multiple modules

Do not create a proposal for a localized bug fix, test-only or documentation-only change, or behavior-preserving refactor. Keep the process proportional to the change.

### Workflow

1. Read the relevant main specs with `pnpm exec openspec list --specs` and inspect the implementation, tests, schemas, and docs that define current behavior.
2. For unclear or broad work, explore first. Otherwise create a proposal with the `openspec-propose` skill; include scope, affected capabilities, design constraints, and test/validation tasks.
3. Review the proposal before implementation. Implement only after the user authorizes the work, using the `openspec-apply-change` skill where available.
4. Update the main specs to match the implemented behavior, run focused tests and `pnpm exec openspec validate --all`, and submit the implementation PR. Keep the change active while the PR is open, even when all tasks and checks are complete.
5. Archive with the `openspec-archive-change` skill only after a stable GitHub release containing the implementation has been published from `main`. A merge into `beta` (including beta preparation for a later main release), a merge into `main` before release, or a beta/prerelease publication is not sufficient. Before any archive-related write:
   - Verify the implementation PR belongs to this change and has `state: MERGED`, a non-null `mergedAt`, and `baseRefName: main`, for example with `gh pr view <number-or-url> --repo DIGITALLNature/DigitallPower --json state,mergedAt,baseRefName,mergeCommit,url`.
   - Verify a GitHub release containing that implementation is published and is neither a draft nor a prerelease, for example with `gh release view <tag> --repo DIGITALLNature/DigitallPower --json isDraft,isPrerelease,publishedAt,tagName`.
   - Fetch the latest `main` and release tag, then verify the PR merge commit is an ancestor of the release tag and the release tag commit is reachable from `origin/main`.
   - If the PR, release, or commit ancestry cannot be verified, report the blocker and leave the change active. Completed tasks, green CI, approval, closing without merging, beta integration, or an unrelated release are insufficient. Archive only as a separate post-release follow-up using a checkout containing the released implementation, never during beta preparation or in the implementation PR.
6. Refresh generated Copilot instructions with `pnpm exec openspec update`; do not post-process or hand-edit generated files. The generated examples use `openspec` as shorthand: run them through `pnpm exec openspec`. Apply and archive instructions can also return repository context and advisory `operations.*.guidance` from `openspec/config.yaml`, but not every generated fallback loads them. Follow the mandatory archive gate above regardless of workflow or optional guidance.

### Where knowledge belongs

- `openspec/specs/` describes current requirements and externally observable behavior. Keep specs concise, organized by capability, and grounded in code, tests, schemas, and docs.
- `openspec/changes/` contains active proposals. Archived changes are history, not a substitute for current specs.
- `docs/architecture/decisions/` records only durable rationale that is not apparent from current behavior. Update its index when adding an ADR.
- Put implementation details and narrow caveats beside the relevant code or tests. Do not create session logs, duplicate API reference material, or migrate old notes solely to preserve them.
- The README is the landing page. Detailed user-facing documentation lives in `docs/`. Update the README only when the project overview, installation, or quick start change; put everything else in `docs/`.

Do not add a knowledge file after every non-trivial edit. Persist information only when one of these canonical sources would otherwise be missing a durable requirement, decision, or actionable constraint.
