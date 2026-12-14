# Design

## Context

See proposal.md. `CopyComponentsCommand` checks target membership after app stripping, but currently treats detected late additions as a warning while allowing the command and any following field-protection phase to succeed.

## Goals / Non-Goals

**Goals:**
- Propagate detected incomplete cleanup as command failure.
- Preserve the reported remaining components and prevent later protection writes.

**Non-Goals:**
- Retry cleanup or claim rollback.
- Detect components Dataverse adds after the final membership check.

## Decisions

- Make the copy execution result indicate whether the final strip check found unplanned components. The command will stop before field protection and return failure when cleanup is incomplete.
- Keep the final check diagnostic and the existing partial-effect report; do not throw away the specific remaining-component details.

## Risks / Trade-offs

- [Existing automation may now receive a failure when late components remain] → Document the exit status and direct users to inspect the listed target components.
- [Dataverse may add components after the final check] → Keep the existing warning to inspect the solution before deployment; this change only fails when leftovers are detected.

## Migration Plan

No data migration is needed. Automation should stop on the new failure, review and remove listed leftovers explicitly, then rerun; the command will not treat components already present before a retry as new cleanup candidates.
