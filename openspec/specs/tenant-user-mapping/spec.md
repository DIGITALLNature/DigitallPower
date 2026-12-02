# tenant-user-mapping Specification

## Purpose

Help administrators prepare and review user mappings for Power Platform tenant-to-tenant
environment migrations, and export a file in Microsoft's documented format.

## Requirements

### Requirement: User mapping command surface

The CLI SHALL expose `usermapping init` to prepare a draft and `usermapping export` to
validate an edited draft and generate a migration CSV. Help and shell completion SHALL
include both commands.

#### Scenario: Command help
- **WHEN** a user requests help for either user-mapping command
- **THEN** the CLI describes its inputs, output and applicable options

### Requirement: Source user selection

Draft preparation SHALL use the selected source Dataverse environment. It SHALL include
users whose access mode is Read-Write, whose application ID is absent, whose directory
state is known to be present, and whose Windows Live ID is nonblank. Enabled and disabled
users meeting these criteria SHALL be included.

#### Scenario: Disabled user with an existing directory account
- **WHEN** a disabled Read-Write user has no application ID, a present directory state and a Windows Live ID
- **THEN** the user appears in the draft

#### Scenario: Application or non-Read-Write user
- **WHEN** a source user has an application ID or an access mode other than Read-Write
- **THEN** the user is not included in the mapping draft

#### Scenario: All source pages are read
- **WHEN** eligible users are present on multiple Dataverse result pages
- **THEN** the draft includes eligible users from every page

### Requirement: Excluded source identities are visible

Users with a missing Windows Live ID or a deleted, not-found, or unknown directory state
SHALL be excluded from the draft and reported with the reason. The CLI SHALL NOT claim
that an unknown directory state confirms deletion.

#### Scenario: Deleted source identity
- **WHEN** a Read-Write user has a directory state indicating soft deletion or a missing account
- **THEN** the CLI excludes the user and reports the recorded state

#### Scenario: Missing identity information
- **WHEN** a Read-Write user has no Windows Live ID or the directory state is unavailable
- **THEN** the CLI excludes the user and identifies the user and reason in its output

### Requirement: CSV draft is the default

`usermapping init` SHALL create a CSV draft by default with the exact header
`Source,Destination`, comma delimiters, and one row per selected user. Destination values
SHALL initially be empty. The CLI SHALL identify the file as a draft, not an upload-ready
mapping, and SHALL present additional review information in the console.

#### Scenario: Default draft
- **WHEN** preparation succeeds without a format option
- **THEN** the CSV contains each selected source Windows Live ID and an empty destination
- **AND** the CLI indicates that the mapping needs completion before upload

### Requirement: Workbook draft supports customer review

An explicit workbook format SHALL create an `.xlsx` draft containing source identifiers,
editable destination identifiers, an explicit `Ignore` field, and user review information.
Users SHALL be able to add supporting sheets and use Excel formulas or macros in their own
editing workflow.

#### Scenario: Customer reviews a workbook
- **WHEN** the user requests workbook output
- **THEN** the workbook includes active and disabled selected users with their source identity and review status
- **AND** destination and ignore decisions can be edited without deleting source rows

#### Scenario: Review cell exceeds Excel's limit
- **WHEN** a generated review cell exceeds 32,767 UTF-16 code units
- **THEN** its value is shortened to at most 32,764 UTF-16 code units followed by `...`
- **AND** truncation does not split a Unicode surrogate pair

#### Scenario: Source identifier exceeds Excel's limit
- **WHEN** a source identifier exceeds 32,767 UTF-16 code units
- **THEN** draft creation fails with a diagnostic instead of truncating the identifier

### Requirement: Explicitly ignored workbook rows remain auditable

Export SHALL omit rows explicitly marked `Ignore` from the generated mapping and report
the omitted users. Ignoring a row SHALL NOT delete or alter any Dataverse user or record.
An empty `Ignore` cell SHALL include the row. CSV draft rows are excluded by removing
them from the edited draft.

#### Scenario: Former employee is ignored
- **WHEN** a customer marks a workbook row as ignored
- **THEN** the exported CSV omits that row and the CLI reports the omission
- **AND** the workbook and Dataverse records remain unchanged

#### Scenario: A worksheet row is hidden
- **WHEN** a workbook row is hidden or filtered but is not explicitly ignored
- **THEN** export still processes the row

### Requirement: Workbook export reads saved values without executing code

Export SHALL accept edited `.xlsx` and `.xlsm` drafts without executing macros or
calculating formulas. It SHALL read saved cell values and fail for missing or error-valued
formula results in exported fields. Guidance SHALL warn that cached values can be stale.

#### Scenario: Saved lookup result
- **WHEN** a destination formula has a saved non-error value
- **THEN** export uses that saved value without running Excel

#### Scenario: Formula has no usable saved result
- **WHEN** an included mapping field has a formula without a saved value or with a saved error
- **THEN** export fails with a diagnostic identifying the affected row

### Requirement: Validate mapping before publishing

Export SHALL validate all included mapping rows before writing the final file. It SHALL
fail with actionable diagnostics for missing source or destination values, invalid
identifiers, duplicate mappings, or malformed input. It SHALL NOT publish a partial final
CSV when validation fails. A syntactically valid identifier SHALL have exactly one `@`,
non-empty parts on both sides, and no whitespace or control characters.

#### Scenario: Missing destination
- **WHEN** a non-ignored row has no destination value
- **THEN** export fails and identifies the row rather than silently omitting it

#### Scenario: Duplicate mapping
- **WHEN** included rows contain duplicate source or destination identifiers
- **THEN** export fails and identifies the conflicting rows

### Requirement: Final mapping follows Microsoft CSV format

Successful export SHALL create a file named `usermapping.csv` with the exact header
`Source,Destination`, comma-separated fields, and exactly two columns per row. Only
validated, non-ignored mappings SHALL be included.

#### Scenario: Valid edited draft
- **WHEN** all included mappings are valid
- **THEN** export produces the two-column CSV suitable for submission to Microsoft's validation

### Requirement: Output files are protected from accidental replacement

Draft and final output SHALL NOT replace an existing file without an explicit overwrite
option. Export SHALL NOT replace its own input. Errors and cancellation SHALL NOT leave
an incomplete output presented as a successful file.

#### Scenario: Output already exists
- **WHEN** the output file exists and overwrite was not requested
- **THEN** the command fails without changing the existing file

#### Scenario: Export input equals output
- **WHEN** the final output path resolves to the input draft
- **THEN** export rejects the operation even if overwrite was requested

### Requirement: Optional ownership review

Draft preparation SHALL offer optional ownership review for either all suitable tables or
explicitly selected tables. It SHALL identify selected users observed owning records and
present the result in the console or workbook. Ownership SHALL NOT select or exclude users
from the mapping. Selected table logical names SHALL be supplied as a comma-separated
`--tables` list; empty and invalid entries SHALL be rejected before connecting.

#### Scenario: Ownership in a selected table
- **WHEN** ownership review includes a table and an included user owns a visible record in it
- **THEN** the user is identified as an observed owner
- **AND** the user remains in the draft

#### Scenario: Ownership across selected tables
- **WHEN** several tables are selected and different users own visible records in each
- **THEN** the review identifies users observed in any selected table
- **AND** identifies every selected table in which each user was observed
- **AND** all selected users remain in the draft

#### Scenario: Comma-separated table names
- **WHEN** the user provides `--tables account,contact` with `--owners selected`
- **THEN** the review checks both tables
- **AND** the previous repeatable `--table` option is not accepted

#### Scenario: Ownership review is not requested
- **WHEN** a draft is created without ownership review
- **THEN** it does not claim that users without an ownership indicator own no records

### Requirement: Ownership coverage is explicit

Ownership results SHALL identify the checked scope and disclose failures or restricted
visibility. A table that could not be checked SHALL NOT be reported as containing no
owned records. The CLI SHALL NOT claim organization-wide completeness based solely on
records visible to the connection.

#### Scenario: A table cannot be read
- **WHEN** ownership review cannot read a requested table
- **THEN** the user is told the table was not fully checked
- **AND** its users are not represented as confirmed non-owners

### Requirement: Optional workbook assignment review

Draft preparation SHALL offer independent workbook-only options to display security role
names, team names and the source business-unit name for each included user. Each option
SHALL add its corresponding review column only when requested. These observations SHALL
NOT change user selection or the exported mapping.

#### Scenario: Roles from direct and team assignments
- **WHEN** security role review is requested
- **THEN** the workbook lists each distinct role name assigned directly or through a team
- **AND** a role assigned only through teams is marked with `*`
- **AND** a role assigned both directly and through teams is listed once without `*`

#### Scenario: Default business-unit team
- **WHEN** team review is requested
- **THEN** the workbook lists the user's owner and group teams except default business-unit teams
- **AND** shows the number of distinct access teams without listing their names
- **AND** role review still includes roles assigned through those teams

#### Scenario: Unknown team type
- **WHEN** a requested team has a missing or unknown type
- **THEN** draft preparation fails rather than silently omitting the team

#### Scenario: Optional business unit
- **WHEN** business-unit review is requested
- **THEN** the workbook displays each user's source business-unit name

#### Scenario: Failed assignment query
- **WHEN** a requested assignment query fails
- **THEN** draft preparation reports the failure and does not present it as an empty assignment

#### Scenario: Complete paged assignments
- **WHEN** requested roles or team memberships span multiple Dataverse pages
- **THEN** the review includes visible assignments from every page, subject to the workbook cell limit

#### Scenario: Review options with CSV
- **WHEN** workbook-only review options are requested for a CSV draft
- **THEN** preparation rejects the options before connecting

### Requirement: No destination or migration operations

Draft creation SHALL use only the source connection. Export SHALL be offline and SHALL NOT
require a Dataverse connection. Neither command SHALL provision, delete, or update users,
reassign records, query the destination tenant, or execute a tenant migration.

#### Scenario: Offline export
- **WHEN** a user exports a completed local draft without a configured connection
- **THEN** export validates and writes the local mapping without authenticating

#### Scenario: Target verification
- **WHEN** export succeeds
- **THEN** the CLI does not claim that target accounts or licenses were verified
