# WViewer

A small Windows desktop app that shows **several websites and streams side by side**. Pick a layout from 1x1 up to
4x4, put a stream or any web page into each cell, save the arrangement as a **preset** and bring it back later.
Everything runs in the Microsoft Edge WebView2 browser, so pages behave like they do in Edge.

![The start page of an empty view with the settings](docs/images/start-settings-dark.png)

| Presets | Quick links |
|---|---|
| ![Presets as cards](docs/images/presets-dark.png) | ![Quick links list](docs/images/quick-links-dark.png) |

![Editing a preset](docs/images/preset-editor-dark.png)

## Download

Grab the latest `WViewer.exe` from the [Releases](https://github.com/Erik513/WViewer/releases) page and run it - no
installer, nothing to set up (the .NET runtime is inside). Updates are detected automatically afterwards.

The exe is not code-signed, so on first launch Windows SmartScreen may say "Windows protected your PC". Click
**More info -> Run anyway**.

## Features

- **Multiview**: 1x1, 1x2, 2x2, 3x3, 4x4 and the other grids up to 4x4; every cell has its own address. The layout is
  picked from small grid pictures.
- **Presets**: a layout together with all its addresses, shown as cards with a small picture of the layout and the logos
  of their sites. A click loads a preset; the menu of a card loads it in a new window, edits, duplicates or deletes it.
  Search them, and sort them by your own order (drag the cards), by name or by last use - the start page lists them the
  same way. A preset changes only when you save it: the button in the row "Current views" of the settings saves the
  changes of the loaded preset (the window title shows `*` for a changed preset) or, without a preset, the views as a new one;
  it is grey when there is nothing to save. The app starts with the
  preset that was open last and asks to save its changes on closing, on switching to another preset and before an update
  (switch that off per preset in its editor for a window that should always start the same). Without a preset the window
  starts with one empty view, whose card offers the saved presets and the quick links in two lists, the most useful layouts
  and entries to manage presets and quick links. Saving as a new preset asks for a name and refuses one that is taken. A
  preset also keeps the size of its window, "always on top", the hiding title bar, the gaps between the views, covering
  the taskbar and whether fullscreen fills the screen or the window - without asking. An open preset cannot be loaded a second time.
- **Quick links**: your own list of sites (with logos) for fast filling of a view, with the same search and sorting as the
  presets; drag to sort them (keyboard: Ctrl+Up/Down).
- **Settings**: next to the layout, the settings list the presets ("Load preset": only the views and the layout change, the
  window stays as it is) and show every view's address with a button to pick a quick link for it. The section "Edit" has
  two buttons that open a page over the view area, one for the presets and one for the quick links. A preset or a link is edited on that page, in the place of the list; a deletion is asked for in a small window. In the preset editor
  every view shows its place in the layout; drag a view onto another one to swap them.
- **Dragging links**: a click into an address field selects the whole link, which can be dragged at once - onto the field
  of another view to swap the two, or into another program. A link dragged in from outside replaces the one of the field.
- **View panel**: every view has a panel at its top edge (navigation, address, quick links,
  fullscreen, close; the settings are in the title bar). It stays on an empty view; over a page it slides in from a small handle. Click its swap button and then another view, or drag it there, to swap them; drag a link from your browser onto
  a view to open it there (the view is highlighted while you drag).
- **Keys**: F5 reloads the view, F11 switches its fullscreen, Ctrl+L goes to its address, Escape leaves.
- **Ad blocking** (switch in the settings, off by default): downloads the free add-on
  [uBlock Origin Lite](https://github.com/uBlockOrigin/uBOL-home) (GPL-3.0) from its authors and keeps it up to date.
  Ads that a service puts into the video stream itself (Twitch) stay.
- **Signing in**: sign-in popups of websites open as windows of their own and share the logins of the views.
- **Player fullscreen** for YouTube, Twitch and Kick (on by default, switch in the settings): the player of the page fills its view;
  Esc or the button of the player leads back to the page.
- **Fullscreen**: one view fills either the whole screen or just the window (choose in the settings); the other
  views stay loaded behind it.
- **Appearance**: dark (default) or light theme and language (English default, German), and the
  position and size of the main window are remembered.
- **Gaps**: a switch in the settings sets the views apart by a thin gap or lets them fill the window.
- **Title bar**: can hide itself, so that the window is nothing but the views; it returns at the top edge.
- **Maximize**: the maximized app window ends at the taskbar or covers it (choose in the settings).
- **One instance**: starting WViewer a second time brings the running window to the front.
- **Updates**: WViewer checks GitHub for a newer release at start; you can update with one click or skip a version.
- **First start**: no presets, the quick links Twitch and YouTube, dark theme in English, one empty view.

## Requirements

- Windows 10 or 11 (64-bit)
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) - already part of
  current Windows 11 and most Windows 10 installs. WViewer tells you with a download link if it is missing.

## Memory and CPU

Every view is a full browser page, so the load grows with the number of views. As a rough guide from tests with
streams and videos: one view needs around 250 MB, so a 4x4 layout with 16 live pages can take **4 GB of memory or more**;
playing video is the main CPU cost (16 videos of 480p took about two cores of a 20-thread PC). WViewer itself stays
small (about 25 MB). Pages that are covered by a fullscreen view keep running; going back to a smaller layout or closing
a window frees the memory of its views again. Use fewer views, or lower the quality of the streams, if a computer
struggles.

## Where your data lives

| What | Where |
|---|---|
| Presets, quick links, view settings | `%AppData%\WViewer\` (`presets.xml`, `stream-sites.xml`, `view-settings.txt`) |
| Browser profile (logins) | `%LocalAppData%\WViewer\WebView2\` |
| Ad blocker (only if switched on) | `%LocalAppData%\WViewer\AdBlocker\` |
| Error log | `%AppData%\WViewer\logs\wviewer.log` |
| Theme, language | `%AppData%\ErikwnkWFUI\WViewer\` (kept by the UI library) |

Delete a folder to reset that part.

## Building from source

WViewer uses my shared libraries as sibling projects, so clone them next to this repository:

```
repos\
  WViewer\
  ErikwnkWFUI\
  ErikwnkCore\
```

Needs the .NET 8 SDK.

```powershell
dotnet build WViewer.sln
dotnet test  WViewer.sln
```

The release build is one self-contained exe:

```powershell
dotnet publish WViewer/WViewer.csproj -p:PublishProfile=SingleFile
```

-> `WViewer/bin/Release/publish/WViewer.exe`. To release, raise `<Version>` in `WViewer/WViewer.csproj`, publish,
create a GitHub release tagged `vX.Y.Z` and attach the exe; running copies pick it up on the next start.

## Project layout

```
WViewer/
  Data/        XML stores and system services (presets, quick links, sleep)
  Logic/       models, interfaces and services (layouts, presets, URL handling) - no UI
  UI/          forms and controls built on ErikwnkWFUI (main window, panels, overlay)
  Diagnostics/ error log
WViewer.Tests/ xUnit tests for the logic and stores
```

## License

[MIT](LICENSE)
