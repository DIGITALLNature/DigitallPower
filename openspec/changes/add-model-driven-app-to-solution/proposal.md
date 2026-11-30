# Proposal

## Why

Adding a model-driven app through the maker portal can automatically add extra solution components that are not wanted for deployment. Users need a supported `dgtp solution` operation that adds the app and removes only the additional components introduced by that same operation, rather than cleaning an already-populated solution later.

## What Changes

- Add a `solution add-app` command that adds a model-driven app from the current environment to an unmanaged target solution.
- Capture target membership immediately before the app-add operation and remove newly introduced non-app-bound components after the app is added, preserving components that were already present.
- Preview the target, app, and cleanup policy without writes; report the actual additions and removals during execution, including partial effects if the operation fails.
- Document that removing automatically added components can affect app validity and that the user must validate the app after the operation.

## Capabilities

### New Capabilities
- `solution-app-addition`: Add a model-driven app to an unmanaged solution while cleaning up non-app-bound components automatically introduced by that operation.

### Modified Capabilities
- `cli-command-surface`: Register and expose the new `solution add-app` command through the shared command tree and CLI tests.

## Impact

- Adds a public command and settings type under the `solution` branch.
- Reuses Dataverse solution membership and component-add/remove operations; no new dependencies or configuration are expected.
- Updates solution command reference documentation and CLI command/settings tests.
- Does not modify or clean up components in response to prior maker-portal additions; the cleanup is scoped to the app-add operation executed by this command.
