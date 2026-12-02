# Proposal

## Why

Preparing user mappings for a Power Platform tenant-to-tenant environment migration is a
manual, error-prone task. Administrators need an inventory they can review with the customer
and convert into Microsoft's required CSV without losing sight of historical users.

## What Changes

- Introduce a `usermapping` command branch for preparing and exporting migration mappings.
  The working command names are `init` and `export`.
- Prepare a source-environment user inventory as a CSV mapping draft by default, with an
  optional Excel workbook for review and editing. Select read-write users without an
  application ID, including disabled users whose directory account still exists. Exclude
  users with a known deleted or missing directory account or no source UPN, and report
  those exclusions. Do not describe an unknown directory status as a confirmed deletion.
- Allow customers to supply destination identifiers manually. In the workbook, allow users
  to be explicitly ignored without deleting their Dataverse records; retain those rows for
  review and report them on export. In CSV, remove unwanted rows explicitly. Preserve the
  distinction between an incomplete draft and an exportable mapping.
- Optionally highlight users who own records, checking either selected tables or all
  suitable tables. Report restricted or incomplete ownership checks rather than implying
  full coverage. Ownership does not automatically exclude or migrate a user. Display
  CSV review information in the console rather than producing a separate report. Specify
  selected tables as a comma-separated `--tables` list instead of repeated `--table` options.
- Optionally add workbook review columns for security roles, team memberships excluding
  the automatic business-unit team, and the user's business unit. Include roles assigned
  directly or through teams, marking team-only roles and preferring direct assignment when
  both exist. List owner and group teams by name and summarize access teams by count.
  Shorten overlong workbook review cells with an ellipsis while protecting source identifiers
  from truncation. These observations do not change user selection or the exported CSV.
- Validate a completed CSV draft or workbook and produce Microsoft's `usermapping.csv`
  with only the `Source,Destination` columns. Preserve a clear review path for missing
  values and invalid or duplicate entries.
- Support customer-edited workbooks without requiring `dgtp` to execute Excel macros.
  Generate `.xlsx` workbooks and accept edited `.xlsx` and `.xlsm` files for export.
  Formulas must be calculated and saved in Excel before export; cached results can be stale.
  Missing and erroneous saved formula results must be reported.

This change does not connect to a destination tenant, perform automatic user matching,
delete users, reassign records, or execute the tenant migration. Customers decide whether
source users should be retained or cleaned up before migration.

## Capabilities

### New Capabilities

- `tenant-user-mapping`: Prepare, review, and export user mappings for Power Platform
  tenant-to-tenant migrations.

### Modified Capabilities

None.

## Impact

- Adds a CLI command branch, source Dataverse queries, CSV and optional workbook handling,
  command reference documentation, and focused tests.
- Ownership analysis may require broad Dataverse read permissions and can be costly on
  large environments; its scope and incomplete-result reporting need design.
- Optional security and team reviews require access to the relevant source Dataverse
  assignments and only reflect what that connection can see.
- Workbook support may require dependencies. Destination account existence, licenses,
  migration outcomes for unmapped users, and historical ownership cannot be verified
  through the source connection alone.
- Tracks [issue #245](https://github.com/DIGITALLNature/DigitallPower/issues/245) and
  follows Microsoft's [user-mapping guidance](https://learn.microsoft.com/en-us/power-platform/admin/move-environment-tenant#create-a-user-mapping-file).
