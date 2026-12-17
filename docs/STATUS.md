# Status: partial source, NOT compiled, NOT run

**Label: partial. Not "source-complete".** You asked for the label "source-complete, not run". That label is reserved for a delivery whose full scope is written, and this one is not there yet (see "Not delivered"). What exists is a coherent vertical slice of the requested UWP application.

## What has and has not happened

| Item | State | Evidence |
| --- | --- | --- |
| SQL schema (`Data/Schema.cs`, 17 statements) | **Verified by execution** | All statements run in Python `sqlite3` 3.37.2 with foreign keys on: 9 tables plus `sqlite_sequence`, 8 indexes. This proves the SQL only, not the C# that issues it. |
| XML well-formedness, project item lists vs files, XAML `x:Class` vs code-behind, handler names, SQL table/column names vs schema | **Statically checked** | `python scripts/static-check.py` -> 0 problems, 1 note (`FooterText` declared, unused). Regex based; it cannot check types, overloads or UWP API signatures. |
| C# source (Core, App, tests) | **Statically checked by reading only** | No compiler is available here (no dotnet, mono, or Visual Studio; UWP needs Windows + Visual Studio anyway). |
| Compile of Core, App, tests | **Not run** | |
| Unit tests (245 code lines, MSTest) | **Written, not run** | Expected values were worked out by hand. |
| Seed (10 users, 120 customers, 150 policies, claims, payments) | **Written, not run** | Counts are targets until a run is recorded. |
| Batch jobs, UI screens, restart persistence, desktop acceptance | **Not run** | |
| SQLite on UWP | **Unverified risk** | `Microsoft.Data.Sqlite 1.0.0` is deprecated and lists `uap10.0` only as "computed" compatibility; it may need the SQLite UWP extension SDK. |

## Size (measured by `python scripts/count-loc.py`, run after the final code edit)

- Application: 3534 physical / **3064 code** lines (C#; nonblank, not comment-only).
- Tests: 273 physical / **245 code** lines.
- Target 8,500–11,500 code lines: **not met**. XAML is design markup and is reported separately; SQL lives inside `Schema.cs` and is counted as C#.

## Delivered

Login (PBKDF2-SHA1, per-user salt, lockout, session expiry), first-run seed from the login page, customers and properties, quote with rating and referral decision, bind/cancel/reinstate with a transition table, claims (FNOL, reserve, payment with approval threshold, close, fraud score and SIU flag), four batch jobs, CSV reports (policy, claims, audit) with formula defusing and save-to-file, user maintenance, password change, audit, guarded demo seed and reset (marker check, typed phrase `RESET DEMO DATA`), role-filtered navigation across six UWP pages, project files, solution, manifest.

## Not delivered (omitted from the required scope)

Underwriting beyond the single rating table (moratoriums, rating-table maintenance), billing (invoices, refunds, payment plans, commissions), reinsurance (treaties, cessions), documents/correspondence/tasks/diaries, endorsement and renewal workflows, subrogation/recoveries, claim assignment/activity, customer edit and history screens, audit-search screen (audit is exported as CSV only), configuration screen, DB-level and integration tests, tests of reset/seed guards, a UWP `BackgroundTask` for scheduled jobs, screenshots.

## Known gaps and risks

- Era profile (VS 2015 Update 3, Windows 10 SDK 10586/10240, C# 6, .NET Native) is from memory and **unverified** against vendor pages.
- The App project file, manifest and solution were written from memory of the 2015–2016 formats; expect first-build corrections. The generated logos are plain placeholder squares.
- The seeder's second-policy loop assumes customer ids equal property ids (true only on an empty database, which the seeder requires).
- The reset is not audited (it clears `audit_log`); the UI says so.
- Application-level checks cannot stop someone with direct write access to the database file.
- Web search was unavailable in this session (HTTP 400 from the proxy); Microsoft Learn and NuGet pages were fetched directly instead.
- A download-and-run of the dotnet install script was blocked by a safety check and not retried, so no .NET SDK exists here.

## Next steps

Follow `docs/bring-up-guide.md` on a Windows machine with Visual Studio and send back the first real build errors. For a runnable environment see `docs/licence-and-environment-request.md`.
