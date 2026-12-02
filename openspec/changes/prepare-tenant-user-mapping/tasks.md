# Tasks

## 1. Module and CLI

- [x] 1.1 Add the user-mapping module and its Open XML reference; verify project references and locked restore.
- [x] 1.2 Register `usermapping init` and `export`, their settings and help; verify command-tree and settings-parsing tests cover both paths and their options.
- [x] 1.3 Add command reference documentation for the two-step workflow and verify examples match the registered help.

## 2. Source User Inventory and CSV Draft

- [x] 2.1 Read all pages of source users and select Read-Write, non-application users with a present directory state and Windows Live ID; verify selection, disabled users and later pages with focused tests.
- [x] 2.2 Report missing identities and deleted, not-found or unknown directory states without guessing; verify each exclusion reason and console markup escaping in tests.
- [x] 2.3 Write the default two-column CSV draft with empty destinations and draft guidance; verify quoting, Unicode, output collisions, cancellation and no partial output.
- [x] 2.4 Document source selection, exclusions, draft limitations and personal-data handling; verify the reference matches tested output.

## 3. Workbook Draft and Export

- [x] 3.1 Create the review workbook with editable destinations, explicit `Ignore` decisions and supporting review columns; verify an `.xlsx` round trip and added sheets or columns.
- [x] 3.2 Read CSV, `.xlsx` and `.xlsm` drafts without executing macros; verify saved string formula values, errors, missing cached values and hidden rows.
- [x] 3.3 Validate included rows and report ignored users, missing fields, duplicates and malformed input before writing; verify validation failures cannot produce a partial final file.
- [x] 3.4 Write `usermapping.csv` with the exact two-column format and safe overwrite/input handling; verify offline operation, quoting, cancellation and existing-file preservation.
- [x] 3.5 Document Excel recalculation, macro limitations, `Ignore`, CSV row removal and Microsoft validation; verify the documented steps against workbook and CSV tests.

## 4. Optional Ownership Review

- [x] 4.1 Discover suitable tables and validate all-table or selected-table options; verify unknown tables and incompatible selections fail explicitly.
- [x] 4.2 Page through visible record owners and annotate observed owners without changing user selection; verify selected/all scopes and users found on later pages.
- [x] 4.3 Report checked scope, restricted or failed table reads and incomplete results; verify permission faults, cancellation and the absence of false non-owner claims.
- [x] 4.4 Document ownership cost, permissions and visibility limitations; verify examples match option parsing and console/workbook output.

## 5. Integration Verification

- [x] 5.1 Exercise init-to-edit-to-export for CSV and workbook, including ignored historical users and offline export; verify focused module and CLI tests pass.
- [x] 5.2 Update the main capability spec after implementation and run `pnpm exec openspec validate --all`; verify the change remains active.
- [x] 5.3 Run the focused module tests, CLI tests and solution build; record results and address failures caused by this change.

## 6. Optional Workbook Assignment Review

- [x] 6.1 Add independent workbook-only role, team and business-unit options with validation and CLI settings-parsing tests.
- [x] 6.2 Read all pages of direct and team-assigned roles and memberships; exclude default business-unit teams only from the team list, deduplicate roles, prefer direct assignments and mark team-only roles. Test paging, errors and cancellation.
- [x] 6.3 Add requested workbook review columns and test optionality, role precedence, team exclusion, business-unit output and unchanged final CSV.
- [x] 6.4 Document the options, role marker, assignment visibility and permissions; synchronize the main spec and validate the change.
- [x] 6.5 Run focused module and CLI tests, solution build and OpenSpec validation.

## 7. Selected-table ownership review

- [x] 7.1 Replace `--table` with comma-separated `--tables`; validate trimmed, empty and invalid entries and test actual CLI parsing.
- [x] 7.2 Test selected-table ownership as a union across different users and pages, including users observed in multiple tables and users without ownership.
- [x] 7.3 Update command reference and main specification, then run focused tests and OpenSpec validation.

## 8. Bounded workbook assignment review

- [x] 8.1 List non-default owner and group teams and count distinct access teams; test team types, paging, duplicate memberships, role behavior and invalid team types.
- [x] 8.2 Bound generated workbook review cells with `...`, protect source identifiers and test exact boundaries and Unicode surrogate pairs.
- [x] 8.3 Update the command reference and main specification; run focused tests and OpenSpec validation.

## Workflow follow-up

- Keep the change active until its implementation is merged to `main` and included in a published stable release; verify the PR, release and ancestry before a separate archive follow-up.
