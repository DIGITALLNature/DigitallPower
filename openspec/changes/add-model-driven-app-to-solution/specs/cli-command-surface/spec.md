# Spec Delta

## ADDED Requirements

### Requirement: Solution app-add command is part of the CLI surface

The CLI SHALL register `solution add-app` through the shared command-tree implementation and expose its usage in help and shell completion.

#### Scenario: Command help is available
- **WHEN** a user requests help for `solution add-app`
- **THEN** help describes the target solution, app selector, and dry-run option

#### Scenario: Command registration is smoke-tested
- **WHEN** CLI command-tree structural tests run
- **THEN** they validate the `solution add-app` path without requiring a live Dataverse environment
