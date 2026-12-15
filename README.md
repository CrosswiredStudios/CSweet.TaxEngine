# CSweet.TaxEngine

Version 0.2.2 · .NET 10 · synthetic simulation only

The 2025 settlement layout opts into `signed-nonfarm-v1` for Schedule SE ending on line 4c. The verifier uses the edition's payroll parameters and reconciles the two net amounts to distinct whole Schedule E rows, including at least one loss for each short schedule. It does not infer tax classification or ownership. The private Finance import must verify these against each K-1, recipient and outside basis before projection. A stopped schedule has no tax or Medicare base and does not reduce the other spouse's amount. Do not enable this option in a later layout until its lines, threshold and earned-income treatment are reviewed and tested.

This library runs on the submitting device and independently inside the selected filing service. It verifies the numeric review format from TaxPrep 0.34.0, including employee deductions alongside 2025 family credits, rentals and partnership income. The service’s numeric projection excludes the payroll confirmation text and W-2 images. It cannot certify a return's completeness, legal eligibility, identity, authorization or readiness for filing.

- `DraftReader.Project` checks the annual edition, draft boundaries and selected state. It drops the private narrative, agent messages, aliases and unselected state data.
- `Rules.Check` parses allowlisted numeric fields, reconciles 1040 and 1065 schedules and K-1 allocations, recomputes ordinary income tax, checks selected family and payroll lines, reviews additional schedules and ties states to the federal numbers. California resident and regular LLC computations get additional checks. Other worksheet totals require independent review. An inconsistent or unsupported case must be resolved locally.
- `CheckedDraft.Consent` binds the exact lines to a specific operator, account, server-assigned submission, case and federal parent. The digest is a comparison value. It cannot authenticate a taxpayer.

For 2025, Form 1065 line 10 can include whole-dollar payments for services on positive ordinary income. The verifier reconciles Schedule K, each K-1 and the deduction total, including line 21. California addbacks arrive as part of the resident worksheet total. The underlying expense categories, statements and each member's state allocation stay on the device.

## Shared calculations

`src/CSweet.TaxEngine.Calculations` is a separate .NET library. `PartnerLossLimit.Calculate` applies cash changes and the current loss independently to each verified opening outside basis before passive review. An excess distribution returns no result. Prior passive losses stay outside this calculation. Version 0.5.0 adds `PartnerLossAdjustment.Calculate` for a verified nondeductible expense included in a federal box 1 loss. Pass the reclassified amount from the applicable edition. Track any expense exceeding basis separately from the remaining ordinary loss and passive suspensions. Its `Itemization.Calculate` accepts reviewed edition parameters and personal amounts. It returns federal and California worksheet values without reading a case, opening a document, choosing a filing destination or making a network call. Version 0.2.0 also provides `BankInterest.Calculate` for personal 1099-INT box 1 income and box 4 withholding plus `BankInterest.Credit` to apply the investment limit and both EIC table lookups in the supported range. Version 0.3.0 adds `PassiveLoss.Calculate`. Pass reviewed annual limits, federal modified income and ordered activity amounts for each jurisdiction. It calculates allowed and suspended amounts separately so California K-1 adjustments can change the state loss allocation. The service validator above has a separate format and scope.

Version 0.6.0 adds `MemberDeduction.Allocate`. Pass one filer’s whole-dollar deductible self-employment tax and the verified gross income amounts taken into account for that filer, in stable return order. It apportions the deduction and gives residual dollars to the largest fractions, with ties resolved by row order. Calculate each spouse separately. The caller checks eligibility and the [attribution rule](https://www.law.cornell.edu/cfr/text/26/1.199A-3).

The canonical source lives here. TaxPrep and the Finance client each build a matching source copy so that either repository works without a sibling checkout or a private package feed. Edit the canonical library and its tests first. Update the version for each release. Run the following commands with the two consumer paths, review and commit the generated changes in each consumer, and run the annual checks there.

```sh
dotnet test tests/Engine.Tests -c Release
dotnet pack src/CSweet.TaxEngine.Calculations -c Release
python scripts/sync-calculations.py ../CSweet.Agent.Finance.TaxPrep ../csweet --write
python scripts/sync-calculations.py ../CSweet.Agent.Finance.TaxPrep ../csweet
```

Thresholds and percentages come from TaxPrep's reviewed annual rules. The client regenerates annual constants and independently checks the inputs before mapping any forms.

## Annual review

The edition inputs under `src/CSweet.TaxEngine/Editions` are a checked snapshot of the [TaxPrep rules](https://github.com/CrosswiredStudios/CSweet.Agent.Finance.TaxPrep) and [Finance form mapping](https://github.com/CrosswiredStudios/C-Sweet). Compare local checkouts before release.

```powershell
python scripts/import-edition.py ../CSweet.Agent.Finance.TaxPrep ../C-Sweet
dotnet test -c Release
dotnet pack src/CSweet.TaxEngine -c Release
```

Use `--write` only after checking revised official sources, calculation changes and fixtures. `Editions/Layouts.json` selects a reviewed flow, additional deduction line, state scope and optional state fields for each year. The importer checks all configured years and table fingerprints against the two source repositories. The 2025 settlement flow supports federal and California numeric reconciliation for the reviewed personal and regular LLC cases. The 2026 estimate flow keeps the previous worksheet scope and digest semantics. Add a flow and its tests when the arithmetic changes. Never remap a prior year's columns to fit a newer form.

Use `Rules.Editions`, `Rules.Supports` and `Rules.SupportsJurisdiction` for discovery. The original `Rules.Hash` and `Rules.Revision` remain pinned to 2026. A projection omits local evidence including the W-2 image, payer details, eligibility answers, ownership terms and depreciation history. A positive earned income credit must match a possible published table column. The simulator cannot establish the correct column, eligibility or completeness of attached schedules. Keep the agent interview and independent Finance review.

The 2025 inputs include the [IRS instructions](https://www.irs.gov/pub/irs-prior/i1040gi--2025.pdf), [Form 8995](https://www.irs.gov/pub/irs-prior/f8995--2025.pdf) and [California booklet](https://www.ftb.ca.gov/forms/2025/2025-540-booklet.html). The 2026 edition uses the [federal tax table](https://www.irs.gov/pub/irs-pdf/p1040.pdf), [California tax table](https://www.ftb.ca.gov/forms/2026/2026-540-taxtable.pdf) and [California rate schedules](https://www.ftb.ca.gov/forms/2026/2026-540-tax-rate-schedules.pdf). Inspect its embedded sources for additional programs. In a new year add the reviewed field schema and rules, tests, supported-year routing and versioned packets. Keep historical rules for replay. Never infer support for a new year from the calendar.

Set `CSWEET_TEST_PACKET_DIR` to the directory produced by Finance's `scripts/Test-TaxEdition.ps1` to verify the eleven 2026 examples. Set `CSWEET_TEST_PACKET_2025_DIR` to the annual 2025 output directory to replay the synthetic household and business packets through both federal and California projections. The default build uses a sibling CSweet.TaxFiling.Contracts checkout. Set `UseLocalFilingProjects=false` to test the 0.1.0 NuGet dependency. The service's release check verifies exact package bytes.

