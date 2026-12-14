# Tasks

## 1. Fail on detected incomplete cleanup

- [x] 1.1 Propagate the final app-strip cleanup result from `solution copy-components`; return failure when the final membership check finds unplanned components, preserve partial-effect reporting, and add a focused regression test proving field-protection updates do not run afterward. Verify with the solution test project.
- [x] 1.2 Update the `copy-components --apps strip` reference and the main `solution-copy-field-protection` spec to describe the failure result. Verify with `pnpm exec openspec validate --all`.
