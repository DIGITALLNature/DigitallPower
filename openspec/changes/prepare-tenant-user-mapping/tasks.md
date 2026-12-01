# Tasks

## 1. Module and CLI

- [ ] 1.1 Add the user-mapping module and its Open XML reference; verify project references and locked restore.
- [ ] 1.2 Register `usermapping init` and `export`, their settings and help; verify command-tree and settings-parsing tests cover both paths and their options.
- [ ] 1.3 Add command reference documentation for the two-step workflow and verify examples match the registered help.

## 2. Source User Inventory and CSV Draft

- [ ] 2.1 Read all pages of source users and select Read-Write, non-application users with a present directory state and Windows Live ID; verify selection, disabled users and later pages with focused tests.
- [ ] 2.2 Report missing identities and deleted, not-found or unknown directory states without guessing; verify each exclusion reason and console markup escaping in tests.
- [ ] 2.3 Write the default two-column CSV draft with empty destinations and draft guidance; verify quoting, Unicode, output collisions, cancellation and no partial output.
- [ ] 2.4 Document source selection, exclusions, draft limitations and personal-data handling; verify the reference matches tested output.

## 3. Workbook Draft and Export

- [ ] 3.1 Create the review workbook with editable destinations, explicit `Ignore` decisions and supporting review columns; verify an `.xlsx` round trip and added sheets or columns.
- [ ] 3.2 Read CSV, `.xlsx` and `.xlsm` drafts without executing macros; verify saved string formula values, errors, missing cached values and hidden rows.
- [ ] 3.3 Validate included rows and report ignored users, missing fields, duplicates and malformed input before writing; verify validation failures cannot produce a partial final file.
- [ ] 3.4 Write `usermapping.csv` with the exact two-column format and safe overwrite/input handling; verify offline operation, quoting, cancellation and existing-file preservation.
- [ ] 3.5 Document Excel recalculation, macro limitations, `Ignore`, CSV row removal and Microsoft validation; verify the documented steps against workbook and CSV tests.

## 4. Optional Ownership Review

- [ ] 4.1 Discover suitable tables and validate all-table or selected-table options; verify unknown tables and incompatible selections fail explicitly.
- [ ] 4.2 Page through visible record owners and annotate observed owners without changing user selection; verify selected/all scopes and users found on later pages.
- [ ] 4.3 Report checked scope, restricted or failed table reads and incomplete results; verify permission faults, cancellation and the absence of false non-owner claims.
- [ ] 4.4 Document ownership cost, permissions and visibility limitations; verify examples match option parsing and console/workbook output.

## 5. Integration Verification

- [ ] 5.1 Exercise init-to-edit-to-export for CSV and workbook, including ignored historical users and offline export; verify focused module and CLI tests pass.
- [ ] 5.2 Update the main capability spec after implementation and run `pnpm exec openspec validate --all`; verify the change remains active.
- [ ] 5.3 Run the focused module tests, CLI tests and solution build; record results and address failures caused by this change.

## Workflow follow-up

- Keep the change active until its implementation is merged to `main` and included in a published stable release; verify the PR, release and ancestry before a separate archive follow-up.
