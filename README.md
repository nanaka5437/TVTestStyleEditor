# TVTest Style Editor

A standalone Windows GUI tool (.NET 11 / WinForms) for visually editing, previewing, comparing, and syncing `TVTest.style.ini` files.

## Features

- **Comment-Preserving INI Editing**
  - Fully supports `TVTest.style.ini`'s override model (uncommenting `;key=value` to override defaults, re-commenting to restore defaults).
  - Preserves existing comments, unknown/plugin-specific keys, original file encoding (UTF-8 with/without BOM, Shift-JIS), and line endings.
- **Fast Property Grid & Search**
  - Left category tree with active-override count badges and a double-buffered `DataGridView` capable of displaying, searching, and filtering 300+ style entries instantaneously (including an "Enabled overrides only" filter).
  - Typed editors for dimensions with units (`logical px` / `px` / `pt` / `dp`), integers, booleans (`true` / `false`), predefined enums (such as `main-window.corner.style` and `channel-osd.logo.effect`), and strings.
- **Visual Studio Designer-Style Live Preview & Direct Editing**
  - **5 Preview Scenes**: Main Window, Panel, OSD, EPG Program Guide, and Home / Channel Display — automatically switches scenes to match your selected category or key.
  - **Click-to-Select & Box Model Guides**: Clicking any component filters the right property grid to its related keys and highlights `margin` (orange) and `padding` (green) overlays.
  - **Direct Drag-Handle Editing**: Drag the yellow handles on selected elements to resize or adjust margins/padding in real time (hold `Shift` to snap in steps of 4).
  - **Canvas Zoom (100%–300%)**: Zoom with `Ctrl + Mouse Wheel` or the zoom dropdown for precise handle and 1px border adjustments.
  - **Undo / Redo**: Full `Ctrl+Z` / `Ctrl+Y` support across grid edits, canvas drags, bulk margin edits, and preset applications.
  - **TVTest.ini Color Scheme & DPI Preview**: Automatically loads `[ColorScheme]` from the companion `TVTest.ini` in the same folder and previews 100%–200% DPI scaling.
- **Multi-Environment Profiles, Diff Sync & Presets**
  - Register multiple TVTest folders (e.g. `TVTest64bit` and `TVTest64bit TvtPlay`) and switch between them from the toolbar.
  - **Compare & Sync**: View differences between two `TVTest.style.ini` files side-by-side and copy selected settings Left → Right or Right → Left.
  - **Presets**: Apply built-in presets (Windows 11 Rounded Corners, Compact, High DPI / 4K) or save your currently active overrides as reusable custom presets.
- **Safety & Productivity Helpers**
  - **Save & Launch / Restart TVTest** (`Ctrl+Shift+R`): Saves changes and restarts only the `TVTest.exe` instance running from the same folder.
  - **Bulk 4-Side Margin/Padding Editor**: Right-click any `.left`/`.top`/`.right`/`.bottom` key to edit all four sides at once.
  - Unsaved text diff preview, automatic `.bak` backup on save, and one-click **Restore from `.bak`**.
  - Drag-and-drop support for `TVTest.style.ini` files and TVTest folders.
  - OS-following Dark Mode (`System` / `Dark` / `Light`).

## Requirements & Build

- **Environment**: .NET 11 SDK (`net11.0-windows`) on Windows 10 / 11

### Build

```powershell
dotnet build -c Release
```

### Publish Self-Contained Single-File EXE

```powershell
dotnet publish -c Release -o publish
```

The standalone executable will be generated at `publish\TVTestStyleEditor.exe`.

### Release

Pushing a `v*` tag builds and publishes a GitHub release. The EXE version is set from the tag: `v20261229` gives product version `20261229` and file version `2026.12.29.0`. Use `v20261229.1` for another release on the same day; `v1.2.3` also works.

## Project Structure

```text
TVTestStyleEditor/
├── .github/workflows/
│   └── release.yml             # Automated single-file EXE release workflow
├── Models/
│   ├── AppConfig.cs            # Profile, preset, and theme persistence
│   ├── DesignElement.cs        # Interactive preview element & drag bindings
│   ├── StyleIniDocument.cs     # Comment- and encoding-preserving INI parser
│   ├── StyleMetrics.cs         # TVTest-compatible DPI & unit conversion
│   ├── StylePreset.cs          # Built-in and custom preset definitions
│   ├── StyleSchema.cs          # Schema generator from Template.style.ini
│   ├── TVTestColorScheme.cs    # Companion TVTest.ini [ColorScheme] loader
│   └── UndoManager.cs          # Atomic Undo / Redo history stack
├── Resources/
│   └── Template.style.ini      # Official TVTest style template (UTF-8)
├── UI/
│   ├── BulkMarginsDialog.cs    # 4-side margin/padding bulk editor
│   ├── DialogScaling.cs        # High-DPI scaling for dialogs
│   ├── DiffSyncDialog.cs       # Side-by-side file comparison & sync dialog
│   ├── MainForm.cs             # 3-pane main designer window
│   ├── PresetManagerDialog.cs  # Preset browser, saver & applier
│   ├── PreviewCanvas.cs        # Interactive canvas, MainWindow scene & drag handles
│   ├── PreviewCanvas.Scenes.cs # Panel, OSD, Program Guide & Home Display scenes
│   ├── ProfileManagerDialog.cs # TVTest folder profile manager
│   └── TextDiffDialog.cs       # Unsaved line-diff preview dialog
├── Program.cs
└── TVTestStyleEditor.csproj
```

## License

[MIT License](LICENSE)
