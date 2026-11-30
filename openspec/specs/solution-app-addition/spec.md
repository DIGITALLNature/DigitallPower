# Solution App Addition

## Purpose

Lets users add a model-driven app to an unmanaged solution through dgtp while removing non-app-bound components that Dataverse adds as a side effect of that same operation.

## Requirements

### Requirement: Add a model-driven app to an unmanaged solution

The CLI SHALL add a selected model-driven app from the current environment to an existing unmanaged target solution. The target solution and app SHALL be resolved before any solution membership is changed.

#### Scenario: App and target resolve successfully
- **WHEN** the user invokes `solution add-app` with an existing unmanaged target solution and model-driven app
- **THEN** the selected app is added to the target solution
- **AND** no other solution is modified

#### Scenario: Target solution is missing or managed
- **WHEN** the target solution cannot be found or is managed
- **THEN** the command fails with a diagnostic
- **AND** no solution membership is changed

#### Scenario: Model-driven app is missing
- **WHEN** the selected app cannot be found in the current environment
- **THEN** the command fails with a diagnostic
- **AND** no solution membership is changed

### Requirement: Remove only new non-app-bound components introduced by the add

The command SHALL preserve solution components that were present in the target before the operation, the selected app, and its app-bound components. It SHALL remove newly present non-app-bound components observed after the app-add operation.

#### Scenario: Dataverse expands the solution while adding the app
- **WHEN** Dataverse adds non-app-bound components to the target during the operation
- **THEN** the command removes those newly present components
- **AND** it keeps the selected app and its app-bound components

#### Scenario: The target already contains a component
- **WHEN** a component is present in the target before the app-add operation
- **THEN** the command does not remove that component as part of app cleanup

#### Scenario: Dataverse adds no non-app-bound components
- **WHEN** adding the app does not introduce any non-app-bound components
- **THEN** the command leaves the target unchanged except for adding the selected app and its app-bound components

#### Scenario: An added component cannot be classified
- **WHEN** a newly present component cannot be classified as app-bound or non-app-bound
- **THEN** the command preserves it, reports it, and returns failure for incomplete cleanup
- **AND** if it is found before cleanup, the command does not submit component removals

#### Scenario: New components are detected after cleanup
- **WHEN** a final membership check finds newly present non-app-bound components
- **THEN** the command reports the remaining components and returns failure for incomplete cleanup

### Requirement: Dry-run previews app addition without writes

The command SHALL support a dry-run that resolves the target and app and describes the add-and-cleanup policy without changing Dataverse. Dry-run output SHALL NOT claim to know the exact expansion that Dataverse would produce.

#### Scenario: Valid dry-run
- **WHEN** the user invokes `solution add-app` with `--dry-run` and valid inputs
- **THEN** output identifies the target solution, selected app, and cleanup policy
- **AND** no add or remove operation is submitted

### Requirement: Report partial effects when app addition or cleanup fails

The command SHALL fail explicitly when adding the app or removing an automatically added component fails, and SHALL report confirmed and unconfirmed effects without claiming rollback.

#### Scenario: Cleanup fails after app addition
- **WHEN** adding the app succeeds but removing a newly added non-app-bound component fails
- **THEN** the command returns failure
- **AND** output identifies the app addition and cleanup effects that completed or remain unconfirmed

#### Scenario: App addition fails
- **WHEN** Dataverse reports a failure while adding the app
- **THEN** the command returns failure with the Dataverse error
- **AND** it does not report cleanup as successful

### Requirement: Disclose app validation responsibility

The command's help and documentation SHALL explain that removing automatically added components can leave an app with missing dependencies and that users must validate the app after the operation.

#### Scenario: App is added and cleanup completes
- **WHEN** the command finishes removing newly added non-app-bound components
- **THEN** its output directs the user to validate the app before deployment
