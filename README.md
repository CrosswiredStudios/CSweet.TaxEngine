# CSweet.TaxEngine

Version 0.1.0 · .NET 10 · synthetic simulation only

This library runs on the submitting device and independently inside the selected filing service. It verifies the numeric review format from TaxPrep 0.12.0. It cannot certify a return's completeness, legal eligibility, identity, authorization or readiness for filing.

- `DraftReader.Project` checks the annual edition, draft boundaries and selected state. It drops the private narrative, agent messages, aliases and unselected state data.
- `Rules.Check` parses allowlisted numeric fields, reconciles 1040 and 1065 schedules and K-1 allocations, recomputes ordinary income tax, checks selected family and payroll lines, reviews additional schedules and ties states to the federal numbers. California resident and regular LLC computations get additional checks. Other worksheet totals require independent review. An inconsistent or unsupported case must be resolved locally.
- `CheckedDraft.Consent` binds the exact lines to a specific operator, account, server-assigned submission, case and federal parent. The digest is a comparison value. It cannot authenticate a taxpayer.

## Annual review

The edition inputs under `src/CSweet.TaxEngine/Editions` are a checked snapshot of the [TaxPrep rules](https://github.com/CrosswiredStudios/CSweet.Agent.Finance.TaxPrep) and [Finance form mapping](https://github.com/CrosswiredStudios/C-Sweet). Compare local checkouts before release.

```powershell
python scripts/import-edition.py ../CSweet.Agent.Finance.TaxPrep ../C-Sweet
dotnet test -c Release
dotnet pack src/CSweet.TaxEngine -c Release
```

Use `--write` only after checking revised official sources, calculation changes and fixtures. The active 2026 edition uses the [federal tax table](https://www.irs.gov/pub/irs-pdf/p1040.pdf), [California tax table](https://www.ftb.ca.gov/forms/2026/2026-540-taxtable.pdf) and [California rate schedules](https://www.ftb.ca.gov/forms/2026/2026-540-tax-rate-schedules.pdf). Inspect its embedded sources for additional programs. In a new year add the reviewed field schema and rules, tests, supported-year routing and versioned packets. Keep historical rules for replay. Never infer support for a new year from the calendar.

Set `CSWEET_TEST_PACKET_DIR` to the directory produced by Finance's `scripts/Test-TaxEdition.ps1` to verify all eleven agent examples. The default build uses a sibling CSweet.TaxFiling.Contracts checkout. Set `UseLocalFilingProjects=false` to test the 0.1.0 NuGet dependency. The service's release check verifies exact package bytes.

