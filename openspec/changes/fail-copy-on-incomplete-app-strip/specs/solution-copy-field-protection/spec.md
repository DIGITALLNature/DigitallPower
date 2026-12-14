# Spec Delta

## MODIFIED Requirements

### Requirement: Protection follows successful copying and fails explicitly
Protection SHALL begin only after all copy and app-cleanup operations succeed. Protection updates SHALL be sequential, read back after each update, and stop at the first failure, mismatch, or cancellation. The command SHALL return failure for an unsuccessful run and report partial effects without claiming atomicity or rollback.

#### Scenario: Copying or app cleanup fails
- **WHEN** any copy or app-cleanup step fails
- **THEN** no protection update begins
- **AND** the command reports the failure and any preceding copy effects

#### Scenario: A protection update fails
- **WHEN** copying succeeds but a protection update fails or its read-back is not false
- **THEN** no later protection update is submitted and the command fails
- **AND** output distinguishes copied components, confirmed protected columns, and failed or unconfirmed protection

#### Scenario: Read-back fails after an accepted update
- **WHEN** the update completes but confirmation cannot be retrieved
- **THEN** the command identifies the column as unconfirmed rather than unchanged or rolled back
- **AND** it stops further protection work

#### Scenario: Execution is cancelled
- **WHEN** cancellation occurs after some mutations have completed
- **THEN** no further client mutations are submitted
- **AND** cancellation reporting preserves known completed and unconfirmed effects without claiming server-side rollback

#### Scenario: An unchanged plan is reapplied
- **WHEN** all eligible columns already have protection false and copying succeeds
- **THEN** no protection updates are submitted

#### Scenario: Late components remain after app stripping
- **WHEN** the final membership check for `solution copy-components --apps strip` detects unplanned components still in the target
- **THEN** the command reports the remaining components and returns failure for incomplete cleanup
- **AND** no field-protection updates are submitted
