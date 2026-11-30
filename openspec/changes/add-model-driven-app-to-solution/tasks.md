# Tasks

## 1. Implement direct app addition and scoped cleanup

- [ ] 1.1 Add settings and a `solution add-app` command that resolves the unmanaged target solution and selected app before mutation; verify missing-app/target and managed-target tests fail without submitting Dataverse mutations.
- [ ] 1.2 Reuse or extract target-membership snapshot and cleanup logic; add tests proving newly introduced non-app-bound components are removed while pre-existing components, the selected app, and app-bound components remain.
- [ ] 1.3 Implement non-mutating dry-run and explicit partial-effect reporting for add/cleanup failures; verify dry-run submits no mutations and cleanup failures report completed and unconfirmed effects without claiming rollback.
- [ ] 1.4 Run the focused solution-module tests and verify app-add, cleanup ordering, dry-run, and failure scenarios pass.

## 2. Integrate and document the CLI command

- [ ] 2.1 Register `solution add-app` in the shared command tree and add command-path and settings-parsing coverage; verify the focused CLI tests expose the command and parse its target, app selector, and dry-run option.
- [ ] 2.2 Update `docs/reference/commands/solution.md` with the command syntax, cleanup behavior, dry-run limitation, and app-validation warning; verify examples and help describe the same behavior.
- [ ] 2.3 Run the focused solution-module and CLI test projects together and verify both pass with no live Dataverse dependency.
