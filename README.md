# OneGTMLab.SqlAcceptance

.NET library and command line tool (sqlaccept). Give it a CSV of leads that marketing handed over to sales, with sales' decision on each, and it shows how many were accepted, rejected and still pending. The acceptance rate is accepted divided by accepted plus rejected, so pending leads are left out of it, and the rejection share is rejected divided by the same total (both show n/a when no lead has been decided). It also shows the average and median number of days from handed_over to decided, for decided leads only, and the same counts and acceptance rate per source, sorted by the number of leads and then by name. Decisions are accepted, rejected or pending in any letter case; dates are yyyy-mm-dd. The tool only counts what your file says. A bad decision or date, a decided date earlier than handed_over, a pending lead with a decided date, an accepted or rejected lead without one, missing columns, no rows or a missing file stops the run with an error that names the row, and a non-zero exit code.

Part of the [OneGTMLab](https://www.onegtmlab.dev) free GTM tools. Background on the idea: [sales qualified lead](https://www.onegtmlab.dev/glossary/sales-qualified-lead).

## Install

```
dotnet tool install --global OneGTMLab.SqlAcceptance
# or as a library: dotnet add package OneGTMLab.SqlAcceptance
```

## Use

CSV columns: lead_id, source, handed_over, decision, decided (empty only when pending). Percentages and days are rounded to one decimal. Library: Acceptance.Compute(Acceptance.ParseCsv(text)) returns the totals, the days to a decision and one Counts row per source. Command line: sqlaccept leads.csv (in the example below the project is run from source).

```
$ dotnet run --project src/OneGTMLab.SqlAcceptance -- sample.csv
leads: 12
accepted: 6
rejected: 3
pending: 3
acceptance rate (accepted / (accepted + rejected)): 66.7%
rejection share (rejected / (accepted + rejected)): 33.3%
days from handed over to decision (9 decided leads): average 3.6, median 2.0

source    leads  accepted  rejected  pending  acceptance rate
Source A      5         3         1        1            75.0%
Source B      4         2         2        0            50.0%
Source C      3         1         0        2           100.0%
```

## Test

```
dotnet run --project tests
```

Offline, no network calls, no dependencies beyond the language runtime. MIT licensed.
