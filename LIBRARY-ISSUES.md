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

## State of the issues (2026-12-14, library commits not pushed yet)

| Issue | State | Workaround to keep |
| --- | --- | --- |
| `TextField` placeholder cut off after the box grows | hardened 2026-12-14 (not reproduced in tests: margins now set before the hint is measured, fitted again after a size change) | keep `UI/Controls/PlaceholderRefit.cs` until you checked on screen without it |
| Dialogs and toasts behind an owner with `TopMost = true` | **fixed 2026-12-14**: `AppForm` and popups/toasts become `TopMost` with their owner | try without `UI/Forms/MainForm.TopMost.cs` and the `RaiseToasts` part of `UI/Notifications/ToastNotification.cs`; keep them if it is still wrong |
| `InvalidOperationException` on disposing a `TextField` with the debugger attached | not reproduced, probably WinForms; nothing changed | keep `UI/Controls/SafeDispose.cs` |
| Dark box at the right edge of a `TextField` in a scrolling panel | not reproduced in a test; nothing changed | keep `UI/Forms/SettingsSidebar.cs` |
| `ComboBox.PreferredSize` smaller than its height | not a library fault: a plain WinForms `ComboBox` reports the same | keep the minimum row height in `UI/Controls/Library/LibraryToolbar.cs` |
| A failed update swap is silent (e.g. folder not writable) | **fixed 2026-12-14** (ErikwnkCore): nothing is downloaded for a folder that cannot be written to; the progress window says so and the release page opens | none |
| No drag out of a text box: a click selects and the caret loses the selection (the native box moves its caret in `WM_LBUTTONDOWN`, before `MouseDown`); no swap between two boxes | wish, not built (a design decision for the library; noted in `MIGRATION-FEEDBACK.md`) | `UI/Controls/LinkDrag.cs` (app-wide `IMessageFilter` takes the press first; `EnableSource`/`EnableTarget`) |
| `ToggleSwitches.CreateStandard` needs the tooltips twice (value and `Localize`) plus size 44x24 and left anchor every time; wish: an overload with `Func<string>` texts and a default size | wish | `CreateSwitch` in `UI/Forms/WorkspaceSettingsSidebar.cs` |
| Setting a `ToggleSwitch` / `ComboBox` from code raises the changed event; wish: `SetCheckedSilently` / `SetSelectedSilently` | wish | `Silently` in `UI/Forms/WorkspaceSettingsSidebar.cs` |
| `PropertyTable` label column is about 110 px wide; a longer label does not fit (no wrap or ellipsis) | measured | shorter label text ("View gaps") |
| Pressed standard button: its fill is the accent (`GetStandardLook` in `UIButtonFactory.cs`: `UIColors.BackgroundLighter, UIColors.Primary`), so with the black/white accent of WViewer it turns fully black on the light theme (white on the dark one); wish: a slightly darker (light) or lighter (dark) shade of the resting fill | **fixed 2026-12-14**: a black, white or gray accent gives that shade; a colored accent is unchanged | none |

## Candidates for building blocks of the library

Not bugs: things WViewer built itself that other apps may need too (from `UI/Controls/Library/`).

- `LibraryToolbar`: the row above a list with search box, sort `ComboBox` and an add button.
- `ConfirmBar`: a question with Delete / Cancel inside the page, instead of a window.
- `QuickLinkRow`: a list row with a grip to drag it, Ctrl+Up/Down and a fitting mouse cursor.
- `PresetTile`: an owner-drawn card with an "active" highlight, a menu and drag to sort.
- `LayoutPicker` (`UI/Controls/LayoutPicker.cs`): a grid of small layout pictures to choose from.
- `ViewSlotIcon`: a picture of a grid with one place marked, draggable to swap places.
- `SiteLogo`: the logo of a site in front of a text box, drawn from the address in it.
- `InfoIcon`: the info symbol with a popup (the library already has `Labels.CreateInfoSymbol` as a wish).
- `AddressHighlight` / `DropCover`: a frame that shows a text box or an area as the target while a link is dragged over it.
- `CellHandle`: a small handle at the edge of an area that slides a panel in.

## Reporting further issues

Add them to `C:\Users\Kosta\source\repos\ErikwnkWFUI\docs\MIGRATION-FEEDBACK.md`, section "### WViewer" (what, how to trigger, file and line, workaround).
Do not change code in ErikwnkWFUI or ErikwnkCore.
