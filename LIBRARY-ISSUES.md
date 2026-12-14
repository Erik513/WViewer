# Library issues: answer of the library (2026-12-08)

For the WViewer session. Part 1 is fixed and committed in the libraries (ErikwnkWFUI `04160f3`, ErikwnkCore `6c158de`, local, not pushed; the
`ProjectReference` picks them up). Part 2 is only noted in the library and **not fixed yet**: keep those workarounds.

Paths without a library prefix are relative to `WViewer/WViewer`.

## To do in WViewer, before 1.0.0 is released

The updater is inside the shipped exe, so 1.0.0 has to be built with these commits.

1. **Ask to save before an update.** Set `AppUpdater.BeforeUpdate` (a `Func<Form, bool>`) on the updater WViewer creates:
   - it is called on the UI thread after the user chose "Update now" and before the download, with the owner window (can be null);
   - ask to save the changed preset there; return `false` to stop the update (nothing is downloaded, no release page opens, the version is not
     remembered as skipped, the result is `UpdateOutcome.Cancelled`, the update button asks again);
   - it covers every way to the update, also the button of `VersionPanel` / `CreateUpdateAvailableButton`;
   - save inside the hook: at the end of the update the program is closed with `Application.Exit()`, and a dialog in `FormClosing` does not work then.
     Remove any attempt to ask there.
2. **Nothing to change for the swap:** the helper script of ErikwnkCore now tries the move again for 10 s while the exe is still locked.
3. Build and test, and check once that the hook runs (choose "Update now" with a changed preset, answer "cancel": the program stays open).

## Still open in the library (keep the workarounds)

| Issue | State | Workaround to keep |
| --- | --- | --- |
| `TextField` placeholder cut off after the box grows | verified | `UI/Controls/PlaceholderRefit.cs` |
| Dialogs and toasts behind an owner with `TopMost = true` | not verified | `UI/Forms/MainForm.TopMost.cs`, `UI/Notifications/ToastNotification.cs` |
| `InvalidOperationException` on disposing a `TextField` with the debugger attached | not verified, maybe WinForms | `UI/Controls/SafeDispose.cs` |
| Dark box at the right edge of a `TextField` in a scrolling panel | not verified | `UI/Forms/SettingsSidebar.cs` |
| `ComboBox.PreferredSize` smaller than its height | measured, cause unknown | minimum row height in `UI/Controls/Library/LibraryToolbar.cs` |
| A failed update swap is silent (e.g. folder not writable) | read in the code | none; do not install WViewer into a folder without write access |

## Reporting further issues

Add them to `C:\Users\Kosta\source\repos\ErikwnkWFUI\docs\MIGRATION-FEEDBACK.md`, section "### WViewer" (what, how to trigger, file and line, workaround).
Do not change code in ErikwnkWFUI or ErikwnkCore.
