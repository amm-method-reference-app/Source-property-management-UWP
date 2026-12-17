# Property Insurance Management (UWP, 2015–2016 profile)

**Partial source. Not compiled. Not run. Not "source-complete".** The one executed check is the SQL schema in Python `sqlite3`; everything else is written or statically checked only. See `docs/STATUS.md` for the full table, measured size (3064 app code lines, 245 test code lines against a target of 8,500–11,500) and the list of omitted areas.

A fictional, synthetic-data, non-production training application: UWP (XAML, C# 6) over a local SQLite file in the app's LocalFolder. Layers: XAML pages -> services (authorization, transaction, audit) -> repositories -> SQLite, plus rules, security, reporting, batch. It was modelled on the breadth of the supplied VB.NET WinForms project; no code was copied.

## Layout

- `src/PropertyInsurance.Core` – domain, rules, data, services, security, reporting
- `src/PropertyInsurance.App` – UWP app (6 pages), manifest, project
- `tests/PropertyInsurance.Tests` – MSTest unit tests (not run)
- `scripts/count-loc.py`, `scripts/static-check.py`
- `docs/` – `STATUS.md`, `bring-up-guide.md`, `licence-and-environment-request.md`, `project-summary.html`, `token-usage-and-time.html`

## Safety

Synthetic data only. No credentials in source: demo passwords are typed at first run. Seed and reset refuse any database without the demo marker, refuse UNC paths, and the reset needs the phrase `RESET DEMO DATA`. No network services.

## Build

See `docs/bring-up-guide.md`. Requires Windows with Visual Studio and a Windows 10 SDK.
