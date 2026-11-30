# Design

## Context

See proposal.md for the motivation and specs for user-visible behavior. `solution copy-components --apps strip` already snapshots target membership around its app phase, removes newly introduced components outside its planned set, and reports partial effects. Its source-to-target workflow cannot identify components that were already included in a source solution by the maker portal.

## Goals / Non-Goals

**Goals:**
- Provide a direct, opt-in operation for adding one existing model-driven app to an unmanaged solution.
- Reuse the established membership-diff and partial-effect reporting behavior without broadening the existing copy command.
- Preserve target membership that predates the command.

**Non-Goals:**
- Clean up components added by earlier maker-portal operations or by other commands.
- Guarantee that an app remains valid after automatically added components are removed.
- Change the behavior of `solution copy-components` or its `--apps` modes.

## Decisions

### Add a dedicated `solution add-app` command

Accept the target solution unique name as the command argument and the app unique name with `--app`. Resolve both before mutation and reject a missing or managed target. This is a direct operation on the current environment and does not require the user to select a source solution.

An option on `copy-components` was not selected: that command assembles components from source solutions, and components already listed in a source are part of its explicit copy plan. Reusing it would not solve the maker-portal case.

### Scope cleanup to the app-add operation

Extract or reuse a focused helper for reading target membership and removing newly observed, non-app-bound components. Read membership immediately before adding the selected app, then compare it with membership after the add. Preserve all pre-existing keys, the selected app, and app-bound component types; remove only newly present keys outside that set. Keep the existing entity-last removal ordering so removing a table does not cause redundant child removals.

Do not implement a general solution scrubber or infer provenance from the solution after the operation. Existing membership alone cannot distinguish an old automatic addition from an intentional component.

### Keep dry-run non-mutating and explicit about its limit

Dry-run resolves the target and app and prints the intended operation and cleanup policy. It must not add the app to discover Dataverse's expansion, so it cannot enumerate the exact components that a real operation would later remove.

### Preserve explicit partial-failure reporting

Use the existing command failure-reporting conventions for the add and cleanup phases. If cleanup fails after the app was added, return failure and report completed and unconfirmed effects; do not claim rollback. A later invocation treats any remaining membership as pre-existing and will not silently remove it.

### Keep app validation with the user

Removing non-app-bound components may remove resources the app actually references. State this limitation in help, command documentation, and completion output; direct users to validate the app before deployment. Do not claim that successful cleanup proves app validity.

## Risks / Trade-offs

- [The cleanup can remove components the app needs] → Preserve app-bound components, report exactly what was removed, and direct the user to validate the app before deployment.
- [Concurrent edits during the add-and-diff window may look like automatic additions] → Keep the window limited to the add operation, report each removal, and document that the command should not run alongside other solution edits.
- [A cleanup failure can leave some automatic components in the target] → Return failure and report each confirmed or unconfirmed effect; preserve those leftovers on future runs rather than guessing their provenance.
- [Dry-run cannot enumerate the platform's eventual expansion] → Describe this limit clearly and do not present a simulated component list as authoritative.

## Migration Plan

No migration is required. The command is additive and opt-in; existing `solution copy-components` behavior remains unchanged. Update the solution command reference and CLI examples when the command is implemented.
