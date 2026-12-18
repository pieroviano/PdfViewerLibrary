# Plan: cross-platform PdfViewerLibrary on net10.0 (GTK 4)

## Goal

Ship the viewer controls, forms and utilities of `PdfViewerLibrary` on Windows, Linux and macOS for **`net10.0`**,
using the WinForms emulation in `C:\CommonLibrary\Gtk4.Windows.Forms` (`Gtk.Windows.Forms.Base` + `Gtk.Drawing` over
GtkSharp4/GTK 4). The existing Windows package (`net40;net45;net6.0-windows;net8.0-windows;net10.0-windows`) keeps its
current behaviour. Missing pieces in Gtk4.Windows.Forms are fixed there, following that repo's rules.

## Starting point (verified in the code, 2026-12-18)

### What is already portable

- **The engine is pure C#.** `PdfEngine/src/PdfViewerLibrary.Engine` renders into its own `DibBitmap`
  (`Rendering/Dib/DibBitmap.cs`). It touches `System.Drawing` only at a few edges:
  `PageRenderer.RenderToBitmap`/`OperatorListRenderer.ToBitmap`, `Export/PageImages.cs` (`LockBits` into 24bpp/8bpp
  `Bitmap`s), `Export/PsEncoders.cs` (JPEG via GDI+ `ImageCodecInfo`), and `Export/HtmlExporter.cs` (PNG/JPEG `Save`).
- **The engine is not portable yet**, for two reasons:
  - Its TFMs are Windows-only, and on net6+ it references `System.Drawing.Common` 8.0, which throws
    `PlatformNotSupportedException` outside Windows.
  - `Fonts/SubstituteFont.cs` (`LoadSystem`) looks for system fonts only in `%windir%\Fonts`. Elsewhere it returns
    `null` and degrades: no crash, but different glyphs for non-embedded fonts.
- The native layer (`PdfLibNet/`) is gone. `Utility/PdfWrapperCreator` always returns `Wrapping.Managed.PdfWrapper`.
  `Wrapping/x86` and `Wrapping/x64` are still compiled, against the `Net4x.PdfLibNetLibrary` package, but are
  dead code.

### What ties the library to Windows

| Item | Where | Used for |
|---|---|---|
| Global mouse hooks (`SetWindowsHookEx`) | `UserActivityMonitor/*`, `PdfViewerControl` (`HookManager_MouseDown/Up/Move`, `Hinstance`, `EntryAssembly`) | Link hover and click, zoom rectangle. Screen coordinates converted with `PointToClient`. |
| HDC drawing | `PdfViewerControl.doubleBufferControl1_PaintControl` (`DrawPageHdc(e.G.GetHdc())`), `Internals/PdfToImageHelperInternal` | Painting the page. `Wrapping/Managed/PdfWrapper` turns the HDC back into a `Graphics` (`FromHdc`). |
| HWND geometry | `IPdfWrapper.FitToWidth/FitToHeight/RenderPage*(IntPtr)`, `PdfWrapper.Fit` (`GetClientRect`) | Fit to width or height. |
| XOR rubber band | `PageViewer.DrawRubberFrame` (`Graphics.FromHwndInternal` + `Utility/GdiInterop` `SetROP2`/`LineTo`) | Zoom selection frame. |
| Back buffer from `CreateGraphics()` | `PageViewer` (`BufferedGraphicsContext.Allocate(CreateGraphics(), ...)`) | Double buffering. |
| `GetForegroundWindow` | `PdfViewerControl.IsActive` | Activity check. |
| Raw spooler (`winspool.drv`) | `Utility/RawPrinterHelper`, `PdfViewerControl` print handler | Sends the engine's PostScript (`PrintToFile`) to the printer. |
| Registry | `PdfViewerControl.GetDefaultBrowserPath` | Opening URI links. |
| `System.Configuration` | `PdfViewerControl` (`xpdfrc` app setting) | Configuration. |
| Windows-only packages | `Net4x.WindowsFormsLibrary` (`HiddenForm`, `MessageBoxUtility`), `Net4x.InputBoxLibrary.WinForms`, `Net4x.Win32Library` (all `net*-windows` only), `Net4x.PdfLibNetLibrary` | Base form, message box, input boxes. |

The following packages are already `netstandard2.0` and need no change: `Net4x.UtilityLibrary`, `Net4x.CoreLibrary.*`
and `Net4x.Configuration.Library`.

### What Gtk4.Windows.Forms provides and lacks (relevant to this library)

- The shippable packages `Gtk.Windows.Forms.Base` and `Gtk.Drawing` target `netstandard2.0` over `GtkSharp4` 4.22.4. They
  define the real `System.Windows.Forms` and `System.Drawing` namespaces; the primitives (`Color`, `Point`, ...) are the
  BCL types.
- **Consumer build side effects** (`Gtk.Windows.Forms.Base.targets`, also packed to `buildTransitive/`):
  - `GtkConvertProject` **rewrites the consuming `.csproj`**: it strips `-windows` from the TFMs and removes
    `UseWindowsForms`. You can opt out with `SkipGtkConvert`.
  - `PrepareBuild` runs `ResxProcessor` over the project directory.
- **By design, the following throw `PlatformNotSupportedException`:** `Graphics.GetHdc`/`FromHdc`/`FromHwnd`,
  `Control.WndProc`. There are no hooks and no `NativeWindow`.
- **Recorded deviations:**
  - `CreateGraphics()` is deferred to the next paint and keeps only one live surface, so XOR rubber bands are broken
    (EMULATION-GAPS §2.1).
  - `PrintDocument.Print()` is untested (§2.5).
- **Gaps found while preparing this plan:**
  - `Image.Save(Stream, ImageCodecInfo, EncoderParameters)` ignores the codec and the parameters and writes the
    original data. JPEG quality is not applied.
  - `LockBits` describes the Pixbuf buffer whatever `PixelFormat` you ask for. `PrintingUtils.MonoChrome` (1bpp) and
    the engine's 8bpp and 24bpp paths need real format conversion.
- **Precedent:** `InputBoxLibrary\InputBox.Gtk` (package `Net4x.InputBoxLibrary.Gtk`) already compiles the WinForms
  sources against the GTK layer. It links the shared `.cs` files, excludes the Win32-only ones, defines `GTK`, and removes
  the global `using System.Windows.Forms`.

## Decisions

| # | Question | Decision | Why |
|---|---|---|---|
| 1 | Packaging | **A new project, `PdfViewerLibrary.Gtk/PdfViewerLibrary.Gtk.csproj` → package `Net4x.PdfViewerLibrary.Gtk`, `net10.0` only**, linking the sources of `PdfViewerLibrary/`, as `InputBox.Gtk` does. Adding a `net10.0` TFM to the existing project was rejected. | (a) Gtk's `GtkConvertProject` rewrites the csproj that references it, and `ResxProcessor` edits the `.resx` files in the project directory. Neither may run on the Windows multi-target project. (b) The two builds are different binary contracts: the controls derive from different `Control` types in different assemblies. (c) The same pattern as the InputBoxLibrary keeps the organization consistent. |
| 2 | Engine | Add a **`net10.0` TFM to `PdfViewerLibrary.Engine` with no `System.Drawing` reference.** On that TFM the `Bitmap` APIs are compiled out (`#if`), and the engine returns `DibBitmap` and raw image buffers. The Windows TFMs stay as they are. | The engine stays UI-agnostic and runs and tests headless on Linux without GTK. |
| 3 | JPEG/PNG encoding on net10.0 | A **managed PNG encoder** (`DeflateStream` + CRC) and a **managed baseline JPEG encoder** (ITU T.81, quality tables) in the engine, used only on `net10.0`. | The output is deterministic on every OS, so test baselines hold. It also avoids depending on gdk-pixbuf savers, which vary by distro and by macOS runtime and currently ignore quality. The Windows TFMs keep GDI+, so the Windows output does not change. |
| 4 | Drawing API | Add an interface **`IPdfPortableRendering`** (`DrawPage(Graphics)`, `FitToWidth(Size)`, `FitToHeight(Size)`, `RenderPage(Size, ...)`), implemented by `Managed.PdfWrapper`. The controls use it in **both** builds. `IPdfWrapper` is left unchanged. On GTK its `IntPtr` members throw `PlatformNotSupportedException`. | This keeps the public interface binary compatible for any external implementer. The Windows `DrawPageHdc` already wraps the HDC in a `Graphics`, so drawing on the `Graphics` directly does the same thing without the HDC round trip. The existing `PageViewer` and `ImageAssert` tests verify that. |
| 5 | Platform-specific code | A small internal **platform seam** (`Platform/IPlatformServices` with `Platform/Windows/*` and `Platform/Gtk/*`) for: activity check, opening URIs, the rubber band, raw printing and mouse hooks. Shared files stay free of `#if` except where a seam would be heavier than the condition. | Keeps the shared sources readable. The Windows implementations are the current code, moved without changing behaviour. |
| 6 | Mouse hooks on GTK | **Control-level events** (`MouseDown/Up/Move` of `PageViewer`, already in client coordinates) instead of global hooks. `Hinstance`/`EntryAssembly` remain as no-ops on GTK. | Global hooks have no portable equivalent, and the handlers only need events inside the page view. GTK's implicit grab delivers drag moves outside the control (to verify, Phase 4). |
| 7 | Rubber band and back buffer on GTK | Draw the selection frame as an **overlay in `OnPaint`** and call `Invalidate()` on mouse move. Use `DoubleBuffered = true` and `e.Graphics` instead of `BufferedGraphics` + `CreateGraphics()`. | `CreateGraphics()` is deferred on GTK and GTK 4 is double buffered by itself. Windows keeps its current XOR code behind the seam. Unifying the two is an optional follow-up. |
| 8 | Printing | Primary path: **`PrintDocument` + `PrintPage` drawing the engine's bitmap at printer resolution**, through the GTK print system on every OS. *Print to file* keeps the engine's PostScript (`PrintToFile`). Fallback, if `PrintDocument` cannot be made reliable: send the PostScript to CUPS (`lp -d <queue>`) on Linux and macOS. | `PrintDocument` stays inside the WinForms abstraction and does not need a mapping from printer names to the spooler. Making `PrintDocument.Print()` reliable is Gtk4.Windows.Forms work (it is untested today). |
| 9 | Net4x dependencies | `Net4x.InputBoxLibrary.WinForms` → `Net4x.InputBoxLibrary.Gtk` (exists). `Net4x.WindowsFormsLibrary` → **new `Net4x.WindowsFormsLibrary.Gtk`** in the InputBoxLibrary repo, with the same shared-source pattern. It provides only what the viewer needs (`HiddenForm`, `MessageBoxUtility`) if the full port is not cheap. `Net4x.Win32Library` and `Net4x.PdfLibNetLibrary` are not referenced. `System.Configuration` → the `System.Configuration.ConfigurationManager` package. | Every dependency must have a `net10.0`/`netstandard2.0` asset. |
| 10 | Native GTK runtime | The library does not ship it. Document the requirements: Linux `libgtk-4` (distro packages), macOS `brew install gtk4`, Windows the GtkSharp4 `InstallGtk` target. | This is already the documented split in Gtk4.Windows.Forms (`Gtk.Windows.Forms.Base-Targets-Plan.md`). |

## Phases

### 0. Spikes (about 1 week): turn assumptions into facts

1. Create `PdfViewerLibrary.Gtk` (net10.0, `SkipGtkConvert` not needed since the project is already net10.0, `GTK`
   define, `<Using Remove="System.Windows.Forms" />`), link all of `PdfViewerLibrary/**/*.cs` except `Wrapping/x86`,
   `Wrapping/x64`, `UserActivityMonitor`, `Utility/GdiInterop.cs` and `Utility/RawPrinterHelper.cs`, and **record every
   compile error**. That list replaces the guesses in this plan as the real gap list.
2. Check what `ResxProcessor` does to linked `.resx` files from another directory. It must not modify
   `PdfViewerLibrary/**/*.resx`. If it does, copy the `.resx` files at build time or fix ResxProcessor.
3. Bridge prototype: `DibBitmap` → `Gtk.Drawing.Bitmap` (pixel order BGRA vs the Pixbuf's RGBA, alpha
   premultiplication, stride), drawn in a `Control.OnPaint`. Measure the cost per paint at 200% zoom on an A4 page.
4. Run the GTK runtime on Windows, on Linux (WSL2 + WSLg is enough to start) and, if hardware is available, on macOS.
   Note that `Gtk.Windows.Forms.Automation.Xunit` has no macOS main-thread host yet.

**Exit:** the compile-error list, the resx answer and the bridge timing are written into this plan, and Phases 3–5 are
re-estimated.

### 1. Engine on net10.0 (2–3 weeks)

- Add `net10.0` to `PdfViewerLibrary.Engine`. Under a `ENGINE_NO_GDI` (net10.0) define, compile out `RenderToBitmap`,
  `ToBitmap`, the `Bitmap` return of `PageImages.GetImage` and the GDI+ encoders. Add `DibBitmap`/raw-buffer
  equivalents, for example `PageImages.GetImageData`.
- Add the managed PNG and baseline JPEG encoders, with unit tests: round trip through the engine's own DCT decoder,
  and size and PSNR thresholds per quality level.
- `SubstituteFont.LoadSystem`: search the platform font directories (`/usr/share/fonts`, `/usr/local/share/fonts`,
  `~/.local/share/fonts`, `/System/Library/Fonts`, `/Library/Fonts`) by file name, with per-OS fallback names for
  the CJK families. Do not depend on fontconfig.
- Engine tests: add `net10.0` to `PdfViewerLibrary.Engine.Tests`. Replace the `System.Drawing` use in the
  10 test files that use it with `DibBitmap` comparisons, or keep it on the Windows TFMs only. Run the suite on Linux.

**Exit:** the engine tests pass on `net10.0` on Windows and Linux with the same reference outputs (the system-font
cases may be skipped when no substitute is present, and are listed). The Windows TFMs are unchanged and their tests
still pass.

### 2. Platform seam in the shared sources (1–2 weeks, Windows only, no visible change)

- Introduce `IPdfPortableRendering` (decision 4) and switch `PdfViewerControl`, `PageViewer` and
  `PdfToImageHelperInternal` from `GetHdc`/`IntPtr` to it.
- Move hooks, `GetForegroundWindow`, the registry browser lookup, `RawPrinterHelper` and `GdiInterop` behind
  `IPlatformServices`. The Windows implementation is the current code.
- Replace the registry browser lookup on both platforms with `Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })`.
  This is a deliberate behaviour change: it uses the default URI handler instead of the `htmlfile` association. On
  .NET Core it goes through `xdg-open` and `open` outside Windows.
- Remove `Wrapping/x86`, `Wrapping/x64` and the `Net4x.PdfLibNetLibrary` reference (dead code after the native
  removal). The test project also references that package.

**Exit:** the full `PdfViewerLibrary.Tests` suite passes on `net10.0-windows`. The Windows build has no `#if GTK`
outside `Platform/`.

### 3. Gtk project and dependencies (1–2 weeks)

- `PdfViewerLibrary.Gtk.csproj`: references `Gtk.Windows.Forms.Base`, `Gtk.Drawing`, `Net4x.InputBoxLibrary.Gtk`,
  `Net4x.WindowsFormsLibrary.Gtk`, `System.Configuration.ConfigurationManager`, and the engine as a `ProjectReference`
  (packed like today: `IncludeEngineInPackage`). Also signing (`Signing.props`), versioning from `Directory.NuGet.props`
  (`PdfViewerLibraryVersion`, plus a `GtkWindowsFormsVersion` property, set centrally per the NuGetUtility rule), and
  pack into `Packages/`.
- In the InputBoxLibrary repo: create `WindowsFormsLibrary.Gtk`, compiled against the GTK layer.
- GTK implementations of `IPlatformServices`: overlay rubber band (decision 7), control-level mouse events
  (decision 6), activity check through `Form.ActiveForm`/`ContainsFocus`, and printing (decision 8).
- Add `PdfViewerLibrary.Gtk` to `PdfViewerLibrary.sln` and `.github`/CI, if any.

**Exit:** the package builds on Windows and on Linux (`dotnet build`, no MSBuild/VS dependency).

### 4. Controls and forms on GTK; fixes in Gtk4.Windows.Forms (4–6 weeks, the main risk)

Bring up every control and form against a real GTK session, one at a time, starting with the core control.

| Order | Piece | WinForms features it exercises |
|---|---|---|
| 1 | `PageViewer` | `UserPaint`, `DoubleBuffered`, `HScrollBar`/`VScrollBar`, mouse wheel, cursors, `Invoke` from thread-pool render events |
| 2 | `PdfViewerControl` | `SplitContainer`, `TabControl`, `TreeView` with lazy `BeforeExpand`, `ListView` + `ImageList` thumbnails, `ToolStrip`, `StatusStrip`, file and folder dialogs, `Clipboard.SetText`, `BeginInvoke` |
| 3 | `PDFViewerCtrl`, `PDFImagesThumbView` | `ListView` large icons, background thumbnail updates |
| 4 | Forms: `PdfViewer` (`HiddenForm`), `Search`, `Password`, `ExportJpg` (`NumericUpDown`), `CurrentViewForm`, `About` | Designer code, localized `.resx` (it/es/en) |
| 5 | `ColorControls` | `SetStyle`, `SystemInformation`, custom painting |

For every defect found in Gtk4.Windows.Forms:

1. Write a failing test in `Gtk.Windows.Forms.Tests` or `Gtk.Drawing.Tests`.
2. Fix it in the **durable layer**: a `patches/NNNN-*.patch` for generated code under `Gtk.Windows.Forms/` and
   `Gtk.Drawing/`, or the hand-maintained projects (per that repo's `CLAUDE.md`). Never hand-edit generated files only.
3. Record any deviation you do not fix in `docs/EMULATION-GAPS.md`.

Fixes already known to be needed or likely:

- `Image.Save(Stream, ImageCodecInfo, EncoderParameters)` must encode with the codec and honour JPEG quality. The library
  no longer needs this after decision 3, but consumers of `PdfToImageHelper` returning `Bitmap`s do.
- `LockBits` with an explicit `PixelFormat` (24bpp, 8bpp indexed, 1bpp): convert on lock and write back on unlock.
  `PrintingUtils.GrayScale`/`MonoChrome`/`RawToImage` depend on it.
- `PrintDocument.Print()` end to end, with `PrinterSettings.PrinterName` taken from the GTK dialog (decision 8).
- Verify: mouse capture outside the control while dragging, `Invoke`/`BeginInvoke` from worker threads, lazy
  `TreeView` expansion, `ListView` large-icon images replaced after creation.

**Exit:** the sample app (Phase 6) opens, renders, scrolls, zooms (including with the rubber band), searches,
follows links, shows the outline and thumbnails, exports JPG and text, and prints on Windows and Linux.

### 5. Exports and utilities on GTK (1–2 weeks)

`PdfToImageHelper`, `PdfToTextUtility`, `ExportJpg`, `ExportHtml`, `PrintToFile` and `GetImage`. Public methods that
return `Bitmap` return the `Gtk.Drawing.Bitmap` built through the Phase 0 bridge.

**Exit:** the platform-neutral functional tests (`PdfWrapper*Tests`, `PdfConversionUtilityTests`, ...) pass in the
GTK test project (Phase 6).

### 6. Tests, sample, packaging, documentation (2 weeks)

- `PdfViewerLibrary.Gtk.Tests` (net10.0, xUnit, NSubstitute) using `Gtk.Windows.Forms.Automation.Xunit`
  (`GtkTestFramework`). Link the platform-neutral test files from `PdfViewerLibrary.Test` and port the UI tests to
  `FormDriver`/`UiCapture`. Keep parallelization disabled, as today.
- Gate the visual output with `BaselineStore` screenshots per OS. The engine output is identical across OSes; the
  chrome (toolbars, fonts) is not.
- A sample app `PdfViewer.Gtk` (net10.0) next to `PdfViewer/`.
- Package README: supported OSes, GTK runtime requirements, the API differences (`IntPtr` members throw,
  `Hinstance`/`EntryAssembly` are no-ops, printing model).
- CI: build and test on `windows-latest` and `ubuntu-latest`. macOS runs build-only until the Automation package has
  a main-thread host.

**Exit:** both test suites pass on Windows and Linux, and the package and sample are published to the local
`Packages/` feed.

## Estimate and risks

About **13–19 weeks**, re-estimated after Phase 0. Phase 4 dominates and depends on how many Gtk4.Windows.Forms
defects the viewer exposes.

| Risk | Impact | Mitigation |
|---|---|---|
| Gtk4.Windows.Forms maturity: `PrintDocument` untested, layout pixel artifacts, deferred `CreateGraphics` | Phase 4 grows | Phase 0 compile list; fix with tests through patches; record what is deliberately not fixed |
| Paint cost: converting a large page `DibBitmap` to a Pixbuf/Cairo surface on every paint | Slow scrolling at high zoom | Convert once per render and cache the surface; paint only the visible slice (the control already tracks the view rectangle) |
| HiDPI: GTK scale factor vs WinForms DPI assumptions in `PageViewer` and `RenderDpi` | Blurry or wrongly sized pages | Render at `scale × DPI` and draw scaled; test at 100% and 200% |
| Threading: engine events raised on thread-pool threads | Crashes, since GTK is single threaded | All control updates already go through `Invoke`/`BeginInvoke`; verify that the GTK implementation marshals to the GLib main loop |
| macOS: main-thread requirement, no automation host | Untested platform | Build-only in CI; manual smoke test per release |
| `ResxProcessor`/csproj conversion side effects on shared sources | Corrupts the Windows project | Separate project (decision 1); Phase 0 item 2 |
| Licensing: Gtk4.Windows.Forms packs an LGPL-3 license (per its `CLAUDE.md`, to be confirmed with upstream) | Distribution terms for `Net4x.PdfViewerLibrary.Gtk` | Confirm the license before the first release. Dynamic linking to an LGPL package is normally compatible, but have it reviewed together with the engine's `NOTICE` |

## Out of scope

- `net40`/`net45`/`net*-windows` behaviour changes, beyond the Phase 2 refactor and the URI-opening change.
- WPF or Avalonia front ends.
- Shipping the native GTK runtime.
