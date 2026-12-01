# Proposal

## Why

Preparing user mappings for a Power Platform tenant-to-tenant environment migration is a
manual, error-prone task. Administrators need an inventory they can review with the customer
and convert into Microsoft's required CSV without losing sight of historical users.

## What Changes

- Introduce a `usermapping` command branch for preparing and exporting migration mappings.
  The working command names are `init` and `export`.
- Prepare a source-environment user inventory as a CSV mapping draft by default, with an
  optional Excel workbook for review and editing. Include active and inactive human users;
  identify application and other technical users separately instead of silently treating
  them as eligible mappings.
- Allow customers to supply destination identifiers manually. In the workbook, allow users
  to be explicitly ignored without deleting their Dataverse records. Report omitted users
  and preserve the distinction between an incomplete draft and an exportable mapping.
- Optionally highlight users who own records, checking either selected tables or all
  suitable tables. Report incomplete ownership checks rather than implying full coverage.
- Validate the completed mapping and produce Microsoft's `usermapping.csv` with only the
  `Source,Destination` columns. Preserve a clear review path for missing values and invalid
  or duplicate entries.
- Support customer-edited workbooks without requiring `dgtp` to execute Excel macros.
  Formula evaluation and supported workbook formats require further design.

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
- Workbook support may require dependencies. Destination account existence, licenses,
  migration outcomes for unmapped users, and historical ownership cannot be verified
  through the source connection alone.
- Tracks [issue #245](https://github.com/DIGITALLNature/DigitallPower/issues/245) and
  follows Microsoft's [user-mapping guidance](https://learn.microsoft.com/en-us/power-platform/admin/move-environment-tenant#create-a-user-mapping-file).
