# Proposal

## Why

`solution copy-components --apps strip` can detect unplanned components that remain after Dataverse adds them late, but it currently reports them and still returns success. Automation can therefore continue with an incompletely stripped target solution.

## What Changes

- Make a detected leftover from the final app-strip membership check fail the `copy-components` command.
- Preserve the existing diagnostic and partial-effect reporting; do not retry removal or claim rollback.
- Document that detected incomplete cleanup returns failure.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `solution-copy-field-protection`: specify that detected late app-strip components make the copy incomplete, fail the command, and prevent later protection work.

## Impact

- `src/modules/dgt.power.solution/CopyComponentsCommand.cs`
- `tests/dgt.power.solution.tests/CopyComponentsCommandTests.cs`
- `docs/reference/commands/solution.md`
- `openspec/specs/solution-copy-field-protection/spec.md`
