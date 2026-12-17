# Bring-up guide (untested)

Nothing here has been run. Please send back the first real error you get; fixes should use real compiler output.

1. **Host:** Windows 10 or later with Visual Studio 2015 Update 3 (or a later Visual Studio with the "Universal Windows App Development Tools" and a Windows 10 SDK). Enable Developer Mode in Windows settings. The project targets SDK 10.0.10586.0; retarget in the project properties if only another SDK is installed.
2. **Open** `PropertyInsuranceUwp.sln`. Set the platform to x86 or x64.
3. **Restore packages:** `Microsoft.Data.Sqlite 1.0.0` (deprecated). If the restore or build fails on `uap10.0`, either add the "SQLite for Universal Windows Platform" extension SDK reference to the App project, or move to a current `Microsoft.Data.Sqlite` plus `SQLitePCLRaw` bundle and note it as a deviation.
4. **Build Core first.** Likely failures: `Rfc2898DeriveBytes` / `KeyDerivation` API differences in `PasswordHasher.cs`; `SqliteException` or `SqliteConnection` members that differ in 1.0.0; C# 6 features in the old compiler.
5. **Build the App.** Likely failures: manifest schema, XAML `Page.Resources` styles, `CalendarDatePicker` members.
6. **Tests:** the test project uses `net46` MSTest and references the UWP library, which may not be loadable outside UWP. If so, add a UWP unit-test project (MSTest UWP template) and link the two test files.
7. **Run (F5).** First start shows "first-run setup" on the login page: choose two passwords (10+ characters); the demo database is created in the app's local folder, never in the source tree. Sign in as `demo.admin`.
8. **Reset:** Account and admin -> type `RESET DEMO DATA`.
9. **Record** compile output, test results and the seed counts shown on screen, and paste them into `docs/test-record.md`.
