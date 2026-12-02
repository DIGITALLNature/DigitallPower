# Design

## Context

See the proposal for motivation and the `tenant-user-mapping` spec for the behavior
contract. The current CLI selects one Dataverse connection per invocation; export does
not need it. Dataverse directory state is a source-side observation, not a live check
of either tenant. Microsoft requires a two-column mapping file.

## Goals / Non-Goals

**Goals:**

- Make a customer-edited draft and the uploadable CSV distinct artifacts.
- Keep owner discovery useful without equating visible records with all records.
- Allow local export independently of credentials or Excel installation.

**Non-Goals:**

- Verify directory identities, licenses, or migration results against a target tenant.
- Execute workbook formulas, macros, user deletion, record reassignment, or migration.

## Decisions

### Resource-oriented, two-step CLI

Register `usermapping init <output>` and `usermapping export <input> <output>`. The
default init format is CSV; `--format xlsx` creates a workbook. The final output's
basename must be exactly `usermapping.csv`. Both commands accept `--overwrite`, but
export rejects an output resolving to its own input. Validate paths and options before
authentication. Only init acquires `IDataverseConnection`; export reads local files.
This follows existing resource-oriented commands and avoids an offline conversion
triggering authentication.

### Conservative source selection

Read `systemuser` with all pages, including `systemuserid`, `fullname`,
`windowsliveid`, `accessmode`, `applicationid`, `azurestate`, and `isdisabled`.
Include only `accessmode = 0`, no application ID, `azurestate = 0`, and a nonblank
Windows Live ID. Read nullable attributes explicitly: a missing state is not numeric
zero and must be excluded and reported as unknown, not as deleted. Preserve disabled
users satisfying the other conditions. Report excluded users and reasons in the console.

Use the Windows Live ID requested by Microsoft's migration guide, not display name or
an inferred email address. A missing identifier is excluded rather than guessed. The
source's stored directory state may be stale; do not claim a live Entra check. This
filter is our explicit selection rule, not a claim that Microsoft's saved view has an
identical query.

### Draft and workbook contracts

The CSV draft has only `Source,Destination`, populated with source identifiers and blank
destinations. It is not upload-ready; names, status, exclusions and requested ownership
findings are printed in the console, not in a sidecar file. The customer removes
unwanted CSV rows explicitly.

The generated `.xlsx` has a named mapping sheet with stable headers `Source`,
`Destination`, and `Ignore`, plus review columns for name, disabled state and optional
ownership. Default `Ignore` is false, and an empty cell includes the row. Use an explicit yes/no decision rather than
worksheet visibility or filtering to determine exclusions. Keep customer-added columns
and other sheets outside the export contract; identify the mapping sheet and columns by
name, not position. Read `.xlsx` and `.xlsm` as data without modifying the input or
executing embedded code. Use the existing Open XML SDK dependency with a direct module
reference; do not require Excel or introduce an Excel automation service.

Read a formula's saved cell value, including string values and Excel errors. Missing or
error-valued cached results for included mapping fields fail validation. A saved value
cannot prove freshness: document that the customer must recalculate and save in Excel.
Never silently replace a missing cached result with the formula text or an empty value.
Any unsafe or unsupported workbook structure must fail with a diagnostic.

### Validate, then publish

Use a CSV reader/writer that handles quoting, embedded delimiters and line endings rather
than splitting text on commas. Validate the entire input before writing: exact CSV headers
and two fields per record, required source and destination identifiers, duplicate source
or destination identifiers, and workbook row decisions. Explicitly ignored workbook
rows are listed and omitted; blank non-ignored destinations are errors. A removed CSV
row cannot be detected without the original inventory; do not claim completeness.
Treat identifiers as syntactically valid when they have exactly one `@`, non-empty parts,
and no whitespace or control characters; this does not verify directory accounts.

Write UTF-8 output with exactly the Microsoft header and two comma-separated fields.
Use temporary output in the destination directory and publish only after validation and
successful writing. Preserve existing files without `--overwrite`, handle cancellation
and write failures explicitly, and clean up temporary output. Reject the same input and
output after path resolution. Document the need for Microsoft's own validation, including
target-user existence and licensing.

### Ownership is an optional observation

Offer `--owners all` for all discoverable user-owned tables or `--owners selected`
with comma-separated logical names in `--tables`. Replace the previous repeatable
`--table` option. Trim surrounding whitespace, reject empty or invalid list entries and
reject incompatible or missing table selections before connecting. Without `--owners`,
do not query record ownership.

Retrieve table metadata and query `ownerid` for candidate user-owned tables, paging
through visible records and comparing owner references with selected source user IDs.
Combine observed owners across tables: a user owning a visible record in any selected
table is observed, including users owning records in multiple tables. Ownership never
filters the source users. Report users with observed records, the checked scope, and tables that could not be
checked. An unobserved owner is not proof of no ownership: row-level permissions,
unsupported tables and query faults can limit coverage. Only expected per-table failures
may yield a clearly marked incomplete result; authentication, metadata failures,
cancellation and unexpected errors propagate. Restrict results to information available
to the source connection and avoid exact-count claims.

The all-table scan can be expensive. An aggregate-only approach risks server aggregation
limits and incomplete results; page through records instead and let users select tables.

### Optional workbook security and business-unit review

Offer independent workbook-only options `--roles`, `--teams`, and `--business-unit`.
Query only requested information, except that role review also needs team membership to
find team-assigned roles. Page all assignment queries and surface query failures rather
than displaying them as empty assignments. Results reflect the connection's visibility
and do not establish effective permissions.

The roles column lists distinct role names assigned directly or through any team, including
the default business-unit team. Mark a role with `*` only when it is assigned through a
team and not directly; a direct assignment takes precedence over a team assignment.
The teams column lists owner, security group and office group team names, excluding default
business-unit teams, and shows the count of distinct access teams separately. Count access
teams by ID, not name. Reject missing or unknown team types rather than silently omitting
memberships. Role review continues to include roles from all team types.
The optional business-unit column displays the user's source business-unit name. Review
columns never affect source selection or the final two-column CSV.

Limit generated workbook review cells to 32,767 UTF-16 code units; shorten longer values
to at most 32,764 code units followed by `...`, without splitting a surrogate pair.
Do not truncate the source identifier: fail draft creation with a diagnostic if it exceeds
the cell limit, so an altered identifier cannot enter the exported mapping.

## Risks / Trade-offs

- **[Stale source or formula data]** -> Display the source-state limitation and require
  users to recalculate/save workbooks; validate the result with Microsoft before migration.
- **[Missing historical owner evidence]** -> Report missing or inaccessible tables and
  avoid treating unseen records as absent. Do not promise audit preservation after a move.
- **[Sensitive user information]** -> Keep outputs local, escape console markup, avoid
  unnecessary data, and document that drafts and console output contain personal data.
- **[Large or malformed files]** -> Fail explicitly for malformed CSV or workbook data;
  cover multi-page data, cancellation and ownership query limits in tests.

## Migration Plan

This is an additive CLI capability with no changes to existing configuration or data.
Rollback removes the new commands; files already generated remain local and are not
modified by rollback.
