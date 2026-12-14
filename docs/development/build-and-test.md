# Build & Test

## Prerequisites

- **.NET SDK 10.0** (the SDK version is pinned via [`global.json`](../../global.json))
- **pnpm 12** — install once via `curl -fsSL https://get.pnpm.io/install.sh | sh -`; Node.js 24 is managed automatically via `devEngines` in `package.json` (needed for the TypeScript compile gate in `dgt.power.codegeneration.tests`)
- Network access to `api.nuget.org` (for restore)
- Committed `packages.lock.json` files pin NuGet dependencies for each .NET project; CI restores them in locked mode

## Commands

```bash
pnpm install                 # Install JS tooling, TypeScript compiler, and local OpenSpec CLI (also provisions Node.js 24 via devEngines)
dotnet restore                # Restore dependencies and update project lock files when dependencies change
dotnet build                  # Build the solution
dotnet test                   # Run all tests
dotnet test --treenode-filter "/*/*/Foo"   # Run a subset of tests
pnpm exec openspec validate --specs  # Validate current OpenSpec specifications
```

## Build a local NuGet package

```bash
dotnet pack src/dgt.power/dgt.power.csproj -c Release
```

The resulting `.nupkg` is placed in the `packages/` folder and can be installed locally with:

```bash
dotnet tool install --global --add-source ./packages dgt.power --version <version>
```

## Webresource scaffolding acceptance

The template-specific, opt-in acceptance procedure is documented in the
[webresource scaffolding developer guide](webresource-scaffolding.md). It is separate from routine
.NET builds and tests.
