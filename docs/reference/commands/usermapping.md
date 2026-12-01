# `usermapping` — Tenant migration user mappings

Prepare a source-user mapping draft, review it, and export Microsoft's `usermapping.csv` for
a Power Platform tenant-to-tenant environment migration.

| Command | Description |
|---------|-------------|
| `usermapping init <Output>` | Create a draft from the source Dataverse environment |
| `usermapping export <Input> <Output>` | Validate an edited draft and produce the final CSV offline |

Both commands accept [global options](../configuration.md#global-connectionauthentication-environment-variables).
Only `init` connects to Dataverse; `export` does not authenticate.

## Prepare a draft

```bash
dgtp usermapping init ./draft.csv --connection source
dgtp usermapping init ./draft.xlsx --format xlsx --connection source
```

| Option | Description |
|--------|-------------|
| `--format <Format>` | `csv` (default) or `xlsx`; use the corresponding file extension |
| `--owners <Scope>` | Optionally review visible ownership in `all` or `selected` tables |
| `--table <LogicalName>` | Table to review with `--owners selected`; repeat for multiple tables |
| `--overwrite` | Allow replacing an existing draft |

The source inventory includes Read-Write users without an application ID when Dataverse records
their directory state as present and their Windows Live ID is nonblank. Disabled users meeting
these criteria are included. Users missing an identifier or with a deleted, not-found, or unknown
directory state are excluded and reported. The stored directory state may be stale; check the
source directory before migration.

The CSV draft contains only `Source,Destination`, with empty destinations. It is not ready for
upload. Complete the destination UPNs and remove rows you do not want to map. Because the CSV
does not retain an inventory of removed rows, export cannot detect missing rows.

The workbook's `Mapping` sheet includes source UPNs, destination UPNs, an `Ignore` decision,
names and disabled status. Enter `Yes` in `Ignore` to omit a user; `No` or an empty cell includes
the row. Hiding or filtering a row does not exclude it. Ignoring a user does not delete the user
or change any Dataverse records. Additional columns and sheets may be used for review.

### Optional ownership review

```bash
dgtp usermapping init ./draft.xlsx --format xlsx --owners selected --table account --table contact
dgtp usermapping init ./draft.csv --owners all
```

Ownership review can be expensive, especially with `--owners all`. It requires read access to
the selected tables and only observes records visible to the source connection. Check the
reported scope and any tables that could not be fully queried; an unobserved user is **not**
confirmed to own no records. Observed owners are listed in the console and, for workbook drafts,
in the `Observed ownership` column. Ownership findings do not add or remove users from the draft.

## Export the final mapping

```bash
dgtp usermapping export ./draft.csv ./usermapping.csv
dgtp usermapping export ./draft.xlsx ./usermapping.csv --overwrite
```

Input may be a CSV draft or an `.xlsx` or `.xlsm` workbook. The output filename must be exactly
`usermapping.csv`. `--overwrite` allows replacing an existing output, but never the input draft.
Export checks required UPNs, their syntax and duplicates before writing; fix every reported row
and retry. Each UPN must contain exactly one `@`, nonempty parts on both sides, and no whitespace
or control characters.

For Excel formulas, recalculate and save the workbook in Excel before exporting. Export reads
saved values and does not calculate formulas or execute macros; saved results may be stale.
An explicitly saved empty string is treated like an empty cell. Missing or error-valued formula
results in included mapping fields are rejected.

The final CSV contains exactly `Source,Destination`. Validate it using
[Microsoft's migration guidance](https://learn.microsoft.com/en-us/power-platform/admin/move-environment-tenant#create-a-user-mapping-file).
The command does not verify destination accounts or licenses, match users automatically, or run
the migration.

Drafts, final files, and console output contain personal information. Store and share them
securely, restrict access, and delete copies when no longer needed.
