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
| 4 | Drawing API | Add an interface **`IPdfPortableRendering`** (as shipped: `bool DrawPage(Graphics)`, `void FitToWidth(Size clientSize)`, `void FitToHeight(Size clientSize)`, `bool RenderPage(bool force, bool enableThread)`), implemented by `Managed.PdfWrapper`. The controls use it in **both** builds. `IPdfWrapper` is left unchanged. On GTK the `IntPtr` members (`DrawPageHdc`, `FitToWidth(IntPtr)`, `FitToHeight(IntPtr)`) throw `PlatformNotSupportedException`; the decision goes through `IPlatformServices.SupportsWindowHandles`. | This keeps the public interface binary compatible for any external implementer. The Windows `DrawPageHdc` already wraps the HDC in a `Graphics`, so drawing on the `Graphics` directly does the same thing without the HDC round trip. The existing `PageViewer` and `ImageAssert` tests verify that. `RenderPage` takes no size: the zoom is set by `FitToWidth`/`FitToHeight` or the zoom property, and the render uses the current zoom. |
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

#### Phase 0 findings (date 2026-12-18)

Environment: Windows 11, .NET SDK 11.0.100 building `net10.0`, `Gtk.Windows.Forms.Base`/`Gtk.Drawing` 1.4.2464.26351
from nuget.org, GTK 4.22.4 runtime under `%LOCALAPPDATA%\Gtk`. Branch `xplat/phase0`.

**1. `PdfViewerLibrary.Gtk.csproj` and the compile-error inventory.** The project exists (net10.0, `GTK` define,
`<Using Remove>`, linked sources and `.resx`, engine `ProjectReference`; not in the `.sln` yet). Restore works
(`GtkWindowsFormsVersion` 1.4.2464 added to `Directory.NuGet.props`; `System.Configuration.ConfigurationManager` arrives
transitively through `Net4x.InputBoxLibrary.Gtk`, a direct 10.0.0 reference gives NU1605). A build as specified fails
with **20 errors**; the C# compiler stops at declaration level, so a second, throw-away build with stubs for the missing
namespaces and `HiddenForm` and with the Win32 files re-included (not committed) exposed **23 more errors** in method
bodies. Together:

| Root cause | Count | Representative location | Fix owner |
|---|---|---|---|
| `Net4x.WindowsFormsLibrary` (`HiddenForm`, `MessageBoxUtility`) missing for net10.0 | 3 + 10 cascades (`CS0535` on `PdfViewer`, because the base class is unknown) + 1 | `Forms/PdfViewer.cs(6,7)`, `(18,38)`; `Controls/PdfViewerControl.cs(23,7)`, `(111,57)` | Phase 3, `WindowsFormsLibrary.Gtk` |
| Dead native code: `using PdfViewerLibrary.Wrapping.x64` and `using PdfLibNetLibrary` | 5 + 1 | `Utility/PdfParamHelper.cs(2,33)` (also `ExportHtmlParamsHelper`, `OutlineItemHelper`, `PageLinkGoToHelper`, `PageLinkUriHelper`); `Controls/PdfViewerControl.cs(5,7)` | Phase 2 (the usings are unused, delete them) |
| `PdfViewerLibrary.UserActivityMonitor` (excluded by design) still referenced | 1 | `Controls/PdfViewerControl.cs(11,24)` | Phase 2 seam (decision 5/6) |
| Engine has no net10.0-compatible asset | 1 warning NU1702 + 2 errors | the `ProjectReference` resolves the **net45** engine (`.NETFramework,Version=v4.6.1`); `Wrapping/Managed/ManagedRendering.cs(81,24)`, `(98,24)`: `CS0012` `Bitmap` is in `System.Drawing.Common`, which is not referenced | Phase 1 (net10.0 TFM, decision 2) and `Bitmap` bridge |
| Missing WinForms API in the Gtk layer | 20 | see below | Phase 4, Gtk4.Windows.Forms |
| Win32 (`SetWindowsHookEx`, `GdiInterop`, `RawPrinterHelper`) | 0 when the files are re-included (the throw-away probe did that); **15 more** with the specified exclusions: `HookManager` x13 (`Controls/PdfViewerControl.cs(76-77,349-351,362-363,380-382,...)`), `GdiInterop` x1 (`Controls/PageViewer.cs(404)`), `RawPrinterHelper` x1 (`Controls/PdfViewerControl.cs(914)`) | the P/Invoke declarations compile on net10.0 and only fail at run time on Linux and macOS, but the callers are method-body errors once the files are excluded | Phase 2 seam |

Missing Gtk-layer members (all in the shared sources, all real gaps in `Gtk.Windows.Forms.Base`):
`ContainerControl.ParentForm` x5 (`PdfViewerControl` derives from `UserControl`; real WinForms has no public `Control.ParentForm`; implement it on `ContainerControl`) (`PdfViewerControl.cs(142,144,173,345,376)`); `ListView.TileSize` x3 (`PdfViewerControl.cs(259,1194,2402)`);
`ControlPaint.DrawBorder3D` 4-argument overload x3 (`ColorControls/ColorPicker.cs(712,715,747)`);
`TreeView.BeforeExpand` x2 and `NodeMouseClick` x2 (`PdfViewerControl.cs(342,343,373,374)`);
`ControlPaint.DrawReversibleFrame` (`PdfViewerControl.cs(2172)`) and `ControlPaint.DrawComboButton` (`ColorPicker.cs(769)`);
`ListView.DrawItem` and `TabControl.Selected` (`PdfViewerControl.Designer.cs(174,186)`);
`Form.AutoScaleBaseSize` (`ColorControls/ColorPanelForm.cs(232)`). 22 warnings, none blocking: `CS0436` (type conflicts with
the shim), `CA1416`, `SYSLIB0006/0012/0054`, `CA2200`.
Net: the "guesses" in this plan hold. The surprise is smaller than feared: the WinForms surface the viewer needs is
mostly present; the work is ten missing members plus behaviour (Phase 4), not wholesale porting.

**2. `.resx` and the Gtk targets.** `PrepareBuild` runs `ResxProcessor.exe` on `$(MSBuildProjectDirectory)` only. Linked
`.resx` files live in `PdfViewerLibrary/`, outside that tree, and `git status` after the build shows them untouched.
So the answer is: **no copy step is needed as long as the Gtk project directory contains no `.resx` of its own** (the
processor edits every `*.resx` it finds under the directory, adding a `this_FileName` entry). `GtkConvertProject`
runs `ResxProcessor.dll --convert-project`: for a project that is already `net10.0` without `UseWindowsForms` it is a
no-op (verified: the `.csproj` was unchanged after two builds). Other build side effects seen: NuGetUtility deleted
`gtk.drawing` from the global cache after the build (restore again); `Directory.NuGet.props` was not rewritten.
**Resource names:** the `.resx` links must not carry a `Shared\` prefix. With `Link="Shared\..."` MSBuild names
`Properties\Resources.resx` `PdfViewerLibrary.Shared.Properties.Resources` and `UIStrings(.it/.es).resx`
`PdfViewerLibrary.Shared.Resources.UIStrings[...]`, but the designers look up `PdfViewerLibrary.Properties.Resources` and
`PdfViewerLibrary.Resources.UIStrings`, so every localized string would throw `MissingManifestResourceException`
(forms and controls are named correctly through `DependentUpon`). The project now links `.resx` as
`%(RecursiveDir)%(Filename)%(Extension)`, like `InputBox.Gtk`.
The `Packages/` folder must exist or restore fails with NU1301 (`NuGet.config` `Local` source).

**3. Bridge prototype (`PdfViewerLibrary.Gtk.Spike`, run with `dotnet ...Spike.dll [form]`).** A4 at 200% zoom
(1587x2245 BGRA, 14 MB). Findings from reading `Gtk.Drawing`:
`Bitmap(w, h, stride, format, scan0)` ignores `scan0`; `Bitmap(w, h, fmt)` allocates an RGBA Pixbuf and **PNG-encodes it
(`Image.Pixbuf` setter)**; `LockBits` returns a pointer into the Pixbuf (RGBA, `Rowstride` 6348 = 4 bytes/px, no padding);
`UnlockBits` only drops the cached PNG; and `Graphics.DrawImage` does `new Gdk.Pixbuf(image.PixbufData)`, i.e. it
**re-encodes the bitmap to PNG once after every change and decodes the PNG on every draw**, then scales through a
temporary Cairo surface. Measured:

| Step | Time |
|---|---|
| `new Bitmap(1587, 2245)` (blank PNG encode) | 250-330 ms (first call 2.5 s: native load) |
| `LockBits` | < 3 ms |
| BGRA to RGBA swizzle, opaque, managed unsafe loop | 6-11 ms |
| first `DrawImage` after `UnlockBits` (PNG encode of the whole page) | about 540-675 ms |
| every later `DrawImage` in `Panel.OnPaint` (viewport 800x1000, 1:1 crop or scaled to fit) | 105-150 ms |
| Cairo directly: wrap the BGRA buffer as `ImageSurface(Rgb24)` (zero copy), paint scaled to 800x1000 | 0.01 ms wrap, 90-110 ms paint with the default filter, **1.5-2 ms with `Filter.Fast`** (nearest neighbour: acceptable only for transient states such as live zoom, not for text in fit-to-page views) |

The 'draw to Bitmap' timings include the eager PNG re-encode of the target when `Graphics` is disposed (`Graphics.cs:1748` sets `image.Pixbuf`, and the setter encodes). The 1:1 figure of about 2 ms per paint below was extrapolated in Phase 0 and is now **measured** through the layer's own `Graphics` (`PdfViewerLibrary.Gtk.Tests/BridgePaintCostTests.cs`, a measurement with a bound of 2 s, not a timing gate): a 1587x2245 opaque page from `EngineBitmaps.ToBitmap`, painted into an 800x1000 target through `GtkPlatformServices.DrawImageSection` (the product path), 15 paints in one `Graphics`, Debug build, `Gtk.*` 26354; the Linux run overlapped a Windows test run, so treat the figures as indicative.

| Platform | first paint | 1:1 paint, median (min-max) | scaled to the fit width (800x1131), median (min-max) |
|---|---|---|---|
| Windows (GTK on Windows) | 34 ms | 1.2 ms (1.0-2.1) | 94.6 ms (82-124) |
| Linux (WSL Ubuntu, Broadway, Cairo renderer) | 55 ms | 1.0 ms (0.9-2.6) | 68.4 ms (61-125) |

So the layer, as it is now, already paints 1:1 in about 1 ms (the extrapolation held: no PNG round trip remains on the paint path), but a **scaled** paint still costs about 60-140 ms (about 7-16 fps; the first run gave 70-95 ms, review re-runs gave medians of 140 ms on Windows and 64 ms on Linux) because of the default Cairo filter, as the Phase 0 `Filter.Fast` comparison showed. The target is a `Bitmap` `Graphics` that stands in for the widget paint, not a widget snapshot. The timing includes only the draw calls: the PNG encode of the target that happens when the `Graphics` is disposed is not part of a widget paint and is excluded.

The swizzle is correct for the current Gtk.Drawing RGBA `LockBits`, which deviates from GDI+ (see Phase 4) (pixel check against the synthetic pattern; Cairo `Rgb24`/`Argb32` is B,G,R,A bytes on
little-endian, which is exactly the engine's `DibBitmap` layout, so no conversion and no premultiplication is needed
for an opaque page). The fastest correct path is therefore **not** a `Gtk.Drawing.Bitmap` at all: wrap the `DibBitmap`
buffer in a Cairo `ImageSurface` and paint it. **The spike's first version was unsafe**: `new Cairo.ImageSurface(byte[], ...)`
(CairoSharp4 4.22.4) passes the array straight to `cairo_image_surface_create_for_data`, pinning it only for the duration
of the P/Invoke, so the surface then holds a raw pointer into a movable managed array (the 14 MB page survives only
because LOH arrays are not compacted; thumbnails and renders under 85 KB would corrupt or crash). Use
`ImageSurface(IntPtr data, Format, w, h, stride)` over a buffer that stays pinned for the surface's lifetime
(`GC.AllocateArray<byte>(n, pinned: true)`, a `GCHandle` freed when the surface is disposed, or native memory); the
spike now does this. Require stride == the `Cairo.Format.Rgb24` stride for the width (4*W for the `DibBitmap` BGRA).
`Rgb24` is correct only while `PageRenderOptions.Background` is opaque (default `0xFFFFFFFF`); a non-opaque background
needs `Argb32` with premultiplied alpha. **A new Gtk.Drawing API is needed**:
(a) `Bitmap(int w, int h, int stride, PixelFormat, IntPtr scan0)` must honour `scan0` (copy with swizzle into the Pixbuf,
no PNG), (b) `Image` must keep the Pixbuf/surface as the source of truth and encode to `PixbufData` lazily, and
`Graphics.DrawImage*` must paint from the Pixbuf/surface directly instead of `new Gdk.Pixbuf(image.PixbufData)`, and
(c) ideally a `Graphics.DrawImage` fast path for an unscaled source rectangle (no temporary surface). With (a)-(c), a
page costs about 10 ms to wrap/convert once per render and about 2 ms per paint at 1:1 (unmeasured, see above); without them every paint is
about 110 ms (about 9 fps: dragging a rubber band or scrolling would feel sluggish) and every new page render pays
about 800 ms. Until Gtk.Drawing is fixed, `PageViewer` can draw through `Graphics` on the GTK paint path by doing
nothing more than `DrawImage`; the fix belongs to Phase 4 (and unblocks the Phase 5 exports).
Side finding: a `Control` subclass that overrides `OnPaint` **never receives paint** in `Gtk.Windows.Forms` (no paint
in 20 s); a `Panel` subclass paints at once. `PageViewer` derives from `UserControl`, so check that
`UserControl.OnPaint` fires during Phase 4 step 1.

**4. Runtime.** A `Gtk.Windows.Forms` form (`Application.Run`, `Panel` with `OnPaint`, a `Timer` and
`BeginInvoke(Invalidate)`) **shows and paints on this Windows machine** and closes programmatically
(`form.Close()`); 6 paints, exit code 0. Console noise to expect: `Gtk-CRITICAL gtk_overlay_add_overlay`, `GtkDialog mapped
without a transient parent` (the form), `Cairo.Context is leaking` and three CRITICALs while the window is destroyed.
Not run: WSL Ubuntu has no GTK 4 and no passwordless sudo; macOS unavailable. The Linux and macOS runtime remain
unverified.

**5. Re-estimate.**

| Phase | Before | After | Reason |
|---|---|---|---|
| 1 Engine net10.0 | 2-3 weeks | 2-3 weeks | engine currently resolves as net45 from net10.0: confirmed need |
| 2 Platform seam | 1-2 weeks | 1-2 weeks | five unused `x64` usings and one dead `using` disappear with the removal already planned |
| 3 Gtk project | 1-2 weeks | 2-3 weeks | `WindowsFormsLibrary.Gtk` must be created (13 of the 20 first-build errors); `Packages/` bootstrap |
| 4 Controls/forms + Gtk fixes | 4-6 weeks | 5-7 weeks | 20 concrete missing members, the `Gtk.Drawing` image pipeline (a)-(c) above, `Control.OnPaint` check |
| 5 Exports | 1-2 weeks | 2-3 weeks | `LockBits` format conversion, JPEG quality and `PrintDocument` all depend on the same Gtk.Drawing image work |
| 6 Tests, sample, docs | 2 weeks | 2 weeks | unchanged |

Total: about **15-22 weeks** (was 13-19).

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

- **ICU requirement:** `net10.0` consumers need ICU. The password handling (SaslPrep, NFKC normalisation) fails with
  `InvariantGlobalization=true` (and on hosts without libicu), so the Gtk package and its sample must not enable
  invariant globalization and the documentation must list `libicu` as a Linux prerequisite. Documented in
  `PdfEngine/README.md`.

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

**Behaviour change (done): `LoadPdf` no longer creates the control's handle.** Rendering used to need the HWND
(`RenderPage(IntPtr, ...)`), so `PdfViewerControl.LoadPdf` forced `Handle` to be created. With `IPdfPortableRendering`
it does not: a control that was never shown can load and render a document. The render-finished callbacks, which arrive
on a worker thread, go through `InvokeFromRenderThread`, which does nothing while the handle does not exist or the
control is disposed, and swallows `ObjectDisposedException` and `InvalidOperationException` raised by a handle destroyed
in between. A consumer that relied on the handle being created as a side effect of `LoadPdf` has to create it itself.

**Exit:** the full `PdfViewerLibrary.Tests` suite passes on `net10.0-windows`. No preprocessor condition on GTK (`#if GTK`,
`#if !GTK`, `#elif` or combined forms) in the library sources outside `Platform/` (`PdfViewerLibrary/Platform/` and
`PdfViewerLibrary.Gtk/Platform/`). The only allowed remaining spot is `PdfViewerLibrary/Platform/PlatformServices.cs`,
`PlatformServices.Create()`, the composition root that picks `Windows.WindowsPlatformServices` or `Gtk.GtkPlatformServices`.
Code that differs by type or assembly is split by file, not by condition: `Platform/Windows/*` (excluded from the GTK project)
and `PdfViewerLibrary.Gtk/Platform/Gtk/*` (for example `EngineBitmaps`, the GDI+ vs Gtk.Drawing bitmap bridge). UI and
behaviour differences go through `IPlatformServices`. Framework conditions (`NETFRAMEWORK`, `NET40`, `NET5_0`/`NET6_0`) are
not platform conditions and are allowed. The shared test sources in `PdfViewerLibrary.Test` are outside this criterion and may
use `#if GTK` for harness differences only: input injection, screen capture, waits for deferred GTK mapping, and `Skip` of
HDC/window-handle-only tests that have GTK counterparts.

### 3. Gtk project and dependencies (1–2 weeks)

- `PdfViewerLibrary.Gtk.csproj`: references `Gtk.Windows.Forms.Base`, `Gtk.Drawing`, `Net4x.InputBoxLibrary.Gtk`,
  `Net4x.WindowsFormsLibrary.Gtk`, `System.Configuration.ConfigurationManager`, and the engine as a `ProjectReference`
  (packed like today: `IncludeEngineInPackage`, already in the project; the `Net4x.NuGetUtility` reference, README pack and `InternalsVisibleTo` for `PdfViewerLibrary.Gtk.Tests` with `$(PdfViewerLibraryPublicKey)` are added here). Also signing (`Signing.props`), versioning from `Directory.NuGet.props`
  (`PdfViewerLibraryVersion`, plus a `GtkWindowsFormsVersion` property, set centrally per the NuGetUtility rule), and
  pack into `Packages/`.
- In the InputBoxLibrary repo: create `WindowsFormsLibrary.Gtk`, compiled against the GTK layer.
- GTK implementations of `IPlatformServices`: overlay rubber band (decision 7), control-level mouse events
  (decision 6), activity check through `Form.ActiveForm`/`ContainsFocus`, and printing (decision 8).
- Add `PdfViewerLibrary.Gtk` to `PdfViewerLibrary.sln` and `.github`/CI, if any.

**Exit:** the package builds on Windows and on Linux (`dotnet build`, no MSBuild/VS dependency).

#### Phase 3 results (date 2026-12-18, branch `xplat/phase3`)

`PdfViewerLibrary.Gtk` builds with 0 errors on Windows and in WSL Ubuntu with `dotnet build` (no MSBuild.exe), and
`PdfViewerLibrary.Gtk.Tests` passes on both (224 passed, 6 skipped, 0 failed).

- **Project.** References `Gtk.Windows.Forms.Base`, `Gtk.Drawing`, `Gtk.Resources.Extensions`, `Net4x.InputBoxLibrary.Gtk`,
  `Net4x.WindowsFormsLibrary.Gtk`, `Net4x.UtilityLibrary` and the engine (its `net10.0` asset). `Net4x.NuGetUtility`, the README pack and
  `InternalsVisibleTo` for `PdfViewerLibrary.Gtk.Tests` are in; the project and the tests are in `PdfViewerLibrary.sln`, the spike is not.
  - `Gtk.Resources.Extensions` is referenced explicitly: `Gtk.Windows.Forms.Base` declares it in its build props, which restore does not
    see, so without it the output folder keeps Microsoft's `System.Resources.Extensions` and every designer form dies with
    "Cannot read resources that depend on serialization".
  - `Net4x.NuGetUtility` is referenced on Windows only: its Linux host needs .NET 8 and hangs in `-Prepare` when rolled forward to .NET 10.
  - The root `Directory.Build.Props` is now `Directory.Build.props`: MSBuild on Linux is case sensitive and ignored it, so the version, signing and
    `GtkWindowsFormsVersion` properties were all undefined there.
  - `Net4x.WindowsFormsLibrary.Gtk` 2.0.0.26352 depends on `Net4x.InputBoxLibrary.BaseTypes` and `.Common` 2.0.0.26352, which are not on nuget.org
    (26350 is the newest). They were packed from the InputBoxLibrary repo (`dotnet pack -p:TargetFrameworks=netstandard2.0`) into the local feed.
- **Platform services** (`PdfViewerLibrary.Gtk/Platform/Gtk/GtkPlatformServices.cs`): the rubber line is an overlay of the `PageViewer` paint
  (`DrawRubberLine` remembers the line and invalidates, `PaintOverlay` draws it, `EndRubberLine` forgets it). The mouse events come from
  new internal `PageViewer.PointerDown/PointerUp/PointerMove` events, raised before the viewer filters by page area (its public `MouseUp`/`MouseMove` are
  raised only inside the page and while a drag is on, which would leave `PdfViewerControl._bMouseCaptured` set). The services convert the client
  point to screen with `PointToScreen`, because the handlers of `PdfViewerControl` convert back with `pageViewControl1.PointToClient`; the pair is consistent
  whatever the absolute origin is. Activity is `Form.ActiveForm == FindForm() || ContainsFocus`. Printing is a `PrintDocument` whose `PrintPage` draws
  `IPdfPage.GetBitmap(dpi)` (dpi = printer resolution clamped to 150-300, default 300) fitted into `MarginBounds`; print to file stays PostScript.
- **Bitmap bridge** (`PdfViewerLibrary/Platform/Windows/EngineBitmaps.cs` for GDI+, `PdfViewerLibrary.Gtk/Platform/Gtk/EngineBitmaps.cs` for Gtk.Drawing; split by file, no `#if GTK`; the visible-slice clamp now sits behind `IPlatformServices.DrawImageSection`): `DibBitmap` (BGRA) -> `new Bitmap(w, h, stride, Format32bppArgb, scan0)`, the new Gtk.Drawing constructor that copies once into the Pixbuf with the
  channel swap; `RawImageData` Gray8 -> 8bppIndexed (rows padded to 4 bytes), Rgb24 -> 24bppRgb BGR. One conversion per render, stored as `_rendered`;
  Gtk.Drawing keeps the Cairo surface cached until the pixels change, and `DrawPage` hands `Graphics.DrawImage` only the visible slice of the
  page (clip = `VisibleClipBounds`). Not measured here: the per-paint cost (Phase 4 step 1).
- **Shared-source fixes found by the tests on Linux:** `Thread.SetApartmentState` throws outside Windows (`Utility/ThreadApartment`), `ConvertPdfToFiles` required the `TEMP`
  variable, and `ExportText_ToAnUnwritableTarget_ReturnsTwo` used a backslash path.
- **Compatibility shim:** `Gtk.Windows.Forms` has no converter for `Padding`, which the `.resx` files store as text; `GtkResourceCompatibility` registers one at module load.
  Remove it when the layer provides it.
- **Tests.** The linked files are the `PdfWrapper*Tests`, `PdfConversionUtilityTests`, `TestRecognizePdf`, the model, parameter, engine-selection, hex, string, timeout and URI
  tests, `ColorUtilityTests`, `ImageAssert`, `TestPdfBuilder`, `EncryptedPdfBuilder` and `TestFiles`. `AssemblyInfo.cs` selects `GtkTestFramework`, disables parallelization and
  initializes GTK on the test thread before each test (without it a JPEG export, whose first `Image` is created by a pool thread, kills the host with "OleInitialize failed").
  New GTK tests: `GtkPlatformServicesTests`, `EngineBitmapsTests`, `PortableRenderingGtkTests`.
  - **Not linked** (they need WinForms or GDI+ specifics): `ColorControlsTests`, `DialogTests`, `ManagedStressTests`, `ManagedUiTests`, `PageViewerTests`, `PdfImagesThumbViewTests`,
    `PdfViewerControlTests`, `PdfViewerCtrlTests`,
    `Ui` (its helper), `DrawingUtilityTests` (uses `GdiInterop`, the Win32 GDI wrapper), `PdfPortableRenderingTests` (compares with `DrawPageHdc`/`FitToWidth(Handle)`; replaced by
    `PortableRenderingGtkTests`), `PlatformSeamTests` (`WindowsPlatformServices` and `Ui`; replaced by `GtkPlatformServicesTests`), `TestCollectionBehavior` (the Gtk assembly has its own).
    The four form UI tests are linked since `xplat/w4-formsui` (see "Form UI tests on GTK").
  - **Skipped on GTK** (`#if GTK` `Skip` in the shared test files): `DrawPageHdc_PaintsThePageText` and `FitToWidthAndHeight_ShrinkTheZoomToTheWindow` (HDC and window handle members throw
    `PlatformNotSupportedException` on GTK) and the four `PdfToTextUtility` tests (`RecognizeFile` x2, `RecognizeFiles`, `TestRecognize`): the utility builds a `PdfViewer` form on a
    second thread, which crashes the host on GTK. Phase 5 has to extract the text without the form.

##### Phase 3 review follow-ups

- `NuGet.config` was stored as a symlink (mode 120000, also on `develop`), which is dangling in a Linux clone; it is now a regular file.
- `Gtk.Windows.Forms.Base`, `Gtk.Drawing` and `Gtk.Resources.Extensions` require at least build 26352 (`GtkWindowsFormsMinBuild`): the `Bitmap(w, h, stride, format, scan0)`
  constructor that copies the pixels is only there, and 26351 silently returns empty bitmaps. **Before releasing `Net4x.PdfViewerLibrary.Gtk`, publish** `Gtk.*` 26352,
  `Net4x.InputBoxLibrary.BaseTypes`, `.Common` and `Net4x.WindowsFormsLibrary.Gtk` 26352 and `Net4x.InputBoxLibrary.Gtk`; as built, the package restores only from the local feed.
- Printing: pages are drawn at physical size (points x 100/72) from the page origin minus the hard margin, shrunk only when larger than the paper, and `QueryPageSettings` sets
  the orientation per page (`GetPrintRectangle`, unit-tested; not exercised end to end). Gtk4.Windows.Forms work for Phase 4: the print layer's `RunPrint` ignores `HasMorePages` and
  reports 96-dpi pixel units instead of hundredths of an inch.
- `IsActive` diverges: on Windows it compares the foreground top-level handle with the handle of a child control (always false, so `MouseInPage` is false and the hook handlers of
  `PdfViewerControl` never act); on GTK it is true when the form is active, so link activation, zoom on mouse up (possibly doubled with `PageViewer`) and cursor changes run for the first
  time. Phase 4 decides: fix the Windows check (compare with `FindForm().Handle`) or keep the handlers inert on GTK, and adds a `PdfViewerControl` link/zoom test.
- Phase 5: `EngineBitmaps` creates `Gtk.Drawing` bitmaps on whatever thread renders; the first `Image` initializes GTK there (on Windows a non-STA thread dies with "OleInitialize failed").
  Initialize GTK on the calling thread in `PdfWrapperCreator`, or fix the layer's `Image` static constructor, so console consumers of the exports are safe.
- Phase 5 review: the GTK initialization thread has to pump messages and must not start when GTK is already initialized (fixed, see "Phase 5 results"); a process-isolated test of the STA-initialization path and a `TimeoutException` test for `PdfToTextUtility` are still missing.
- Open nits: `GtkPlatformServices._subscriptions` keeps controls alive until `LoadBegin`/`FormClosing` (same as the Windows static hook events); `NoWarn NU1504` is project wide.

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
- `LockBits` channel order for 32bppArgb/32bppRgb/32bppPArgb: `Bitmap.LockBits` (Gtk.Drawing `Bitmap.cs:642-660`) always
  returns the raw RGBA Pixbuf, whereas GDI+ returns B,G,R,A bytes. Shared code written against GDI+
  (`PrintingUtils.cs:65/94/131`, the engine's `ToBitmap` `Marshal.Copy` of BGRA in `OperatorListRenderer.cs:117-137`,
  relied on by Phase 5) would swap red and blue. Present BGRA on lock (convert, write back on unlock, or keep a
  BGRA-native backing store); fix (a) of the bridge must treat `scan0` as BGRA like GDI+. Record the current behaviour
  in EMULATION-GAPS.
- `LockBits` with an explicit `PixelFormat` (24bpp, 8bpp indexed, 1bpp): convert on lock and write back on unlock.
  `PrintingUtils.GrayScale`/`MonoChrome`/`RawToImage` depend on it.
- `PrintDocument.Print()` end to end, with `PrinterSettings.PrinterName` taken from the GTK dialog (decision 8).
- Verify: mouse capture outside the control while dragging, `Invoke`/`BeginInvoke` from worker threads, lazy
  `TreeView` expansion, `ListView` large-icon images replaced after creation.

**Exit:** the sample app (Phase 6) opens, renders, scrolls, zooms (including with the rubber band), searches,
follows links, shows the outline and thumbnails, exports JPG and text, and prints on Windows and Linux.

#### Phase 4 results (date 2026-12-19, branch `xplat/phase4`; layer branch `xplat/p4-layer` of Gtk4.Windows.Forms)

Windows and Linux (WSL, GTK 4.22.4, WSLg): `PdfViewerLibrary.Gtk.Tests` 518 tests, 512 passed, 6 skipped (the Phase 3 skips), 0 failed, on both OSes.
Exit items, with what each is backed by:

| Exit item | Status | Evidence and limits |
|---|---|---|
| Opens, renders | Verified | `PdfViewerFormScreenshotTests` (main form, **Windows baseline only**: a Linux one depends on the pointer) and `PageViewerPaintTests` (page view baseline per OS). |
| Scrolls | Verified | The linked `PageViewerTests` (wheel and scroll bars). |
| Zooms | Verified for the buttons and `ZoomIn`/`ZoomOut` | The linked `PdfViewerControlTests`. |
| Zoom with the rubber band | **Met** (branch `xplat/w6-zoomrect`) | The mode is reachable through the toolbar "Zoom area" button (`ZoomRectangleMode`): the cursor is a cross, dragging draws the frame as a paint overlay (the same on Windows and GTK; the XOR drawing is gone), releasing zooms so the rectangle fills the view and ends the mode. Tested through the button and the pointer events (`ZoomRectangleUiTests`, `Phase4ExitTests.ZoomRectangle_...`, `PlatformSeamTests`). |
| Searches, outline, thumbnails | Verified by the linked control and thumbnail tests of the Phase 4 commits | Not re-checked one by one in the review pass. |
| Follows links | **Partly verified** | The test calls the private `HookManager_MouseDown` through reflection: the `GtkPlatformServices` pointer path is not exercised, and nothing checks whether `PageViewer`'s own `MouseDown` also starts a pan on the same click. |
| Exports JPG, text | Verified | `ExportJpg` dialog on a real document, `SaveAsText` tests. |
| Prints | **Partly verified** | PDF export through `PrintOperation` (`Print_ThroughPrintDocumentToAFile_...`, `PrintMemoryTests`). WinForms: end to end through "Microsoft Print to PDF" over the GDI path (see "Printing through a real printer"); GTK: to a file through export, and since wave 7 to "Microsoft Print to PDF" by name (see "Wave 7"). |

Decisions and behaviour to know:

- **`IsActive`** differs by design: Windows compares the foreground handle with a child handle (always false, so the hook handlers never act); GTK is true when the form is active or the control has focus, so the link, zoom-on-mouse-up and cursor handlers run for the first time. Documented in `GtkPlatformServices`.
- **Wayland:** `FormStartPosition.CenterScreen` is a no-op (the compositor places the window); screenshots do not depend on the position.
- **`ResizeSource`** (`#if GTK` in `PdfViewerControl`): GTK allocates nested controls over several frames, so the control refits when the page view is resized. Windows keeps `this`. Difference: on GTK moving the splitter refits the page to the width; on Windows it does not. Accepted and recorded here; a late multi-frame Resize after a zoom click can reset the zoom to fit width (the suspected cause of a `ZoomButtons_ChangeTheZoom` flake, not reproduced in 423/423 runs on both OSes). Moving the choice behind `IPlatformServices` is a possible follow-up.
- **Printing memory.** The layer records every page of a job (Cairo snapshots each bitmap that a page draws) before GTK prints the first one; GTK paginates before it draws, so a lazy `PrintPage` needs the handlers raised twice, and freeing a recording after `draw-page` would neither lower the peak nor survive the dialog preview. Measured with a 60-page Letter document printed to a file at 300 dpi: **2151 MB** of private memory growth without a budget, **268 MB** (Windows) and **233 MB** (Linux) with it. The viewer therefore lowers the resolution of a job until the page bitmaps fit in 512 MB (`GtkPlatformServices.PrintMemoryBudget`: Letter pages, 100 pages -> 120 dpi), never below 100 dpi; a document beyond about 600 pages still exceeds the budget. Covered by `PrintMemoryTests`. Recorded in the layer's EMULATION-GAPS 2.5.
- **Repacking the layer.** The Gtk packages version by date (`1.4.2464.<yyddd>`). Repacking at the same number is fine: `Net4x.NuGetUtility` evicts the cached package on build and the packages are not on nuget.org (a restore of a stale cached copy would break every designer form, no Padding converter, but the eviction prevents it). All `Gtk.*` were repacked from the layer branch as **26354** (`-p:VersionSuffix=26354 -p:BuildProjectReferences=false`, one project at a time in dependency order: Drawing, Windows.Forms (Base), Resources.Extensions, FormsDesigner, Automation, Automation.Xunit) and copied into `C:\CommonLibrary\Packages`, the phase worktrees' `Packages/` and the global cache was evicted. `PdfViewerLibrary.Gtk` requires build `$(GtkWindowsFormsMinBuild)` = 26354. Publish the whole set together after a repack.
- **Merge with the user's `PdfViewer.Gtk.Reference`.** The two samples collided in `PdfViewer.Gtk/`. The user's project (`PdfViewer.Gtk.Reference.csproj`, `App.config`, `Program.cs`) is kept; the file argument handling and the engine `ProjectReference` were folded into it; phase 4's own csproj was removed.
- **Localisation** after the merge: the tests expect the French (`Search.fr`, `About.fr`), Spanish (`About.es`: "Acerca de") and Portuguese satellites; a culture without a satellite (`ja`) tests the English fallback. The user's `ExportJpg.{de,fr,it,pt}.resx` had a save filter without `|*.jpg`, which made `FileDialog.Filter` throw (on Windows too); fixed. **Open:** the French `.resx` files are double-encoded or invalid UTF-8 (`Search.fr`, `ExportJpg.fr`, `Password.fr`, `UIStrings.fr`, `PdfViewerControl.fr` show `Ã©`; `About.fr` has a lone Latin-1 byte). Not touched: they are the user's files.
- **Build host note (ICU).** A Linux host without ICU silently drops all satellite assemblies unless `DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=false` is set **at build time**, not only at test time (8 `LocalizationTests` failed with no `PdfViewerLibrary.Gtk.resources.dll` in `it/` and `es/`). Same requirement as the runtime ICU one in Phase 1.
- Layer fixes of this phase (Gtk4.Windows.Forms, see its git log and `docs/EMULATION-GAPS.md`): Padding converter, Resize on `ClientSize` assignment, modal `DialogResult`, default font, `PrintDocument.Print` to a PDF, `DrawBorder3D`, the half-pixel pen shift (now only under a translation), and a pack that fails when the `Gtk.Resources.Extensions` dependency cannot be added to the nuspec.
- Linux layer test run: `TheConverterHonoursTheCultureListSeparator` fails on the no-ICU host (culture data); not related to this phase.

### 5. Exports and utilities on GTK (1–2 weeks)

`PdfToImageHelper`, `PdfToTextUtility`, `ExportJpg`, `ExportHtml`, `PrintToFile` and `GetImage`. Public methods that
return `Bitmap` return the `Gtk.Drawing.Bitmap` built through the Phase 0 bridge.

**Exit:** the platform-neutral functional tests (`PdfWrapper*Tests`, `PdfConversionUtilityTests`, ...) pass in the
GTK test project (Phase 6).

#### Phase 5 results (date 2026-12-18, branch `xplat/phase5`)

All exports and utilities run on GTK. `PdfViewerLibrary.Gtk.Tests` passes on Windows and in WSL Ubuntu with `dotnet test`
(246 passed, 2 skipped: the HDC and window-handle tests, which throw by design; 0 failed), and `PdfViewerLibrary.Test`
(net10.0-windows) passes (402 passed, 0 failed, 0 skipped).

- **`PdfToTextUtility`** (`Internals/PdfToTextUtilityInternal.cs`): under `#if GTK` it loads the document with `PdfWrapperCreator` on a background
  thread and joins the page texts (`ReplaceTabsWithSpaces().ReplaceDiacritics()`, the same transformation as `PdfViewerControl.PdfToText`) with `"\n"`: no form and no UI thread. The timeout
  throws `TimeoutException` and leaves the worker running as a background thread (a thread cannot be aborted on .NET Core). Errors of the worker are rethrown to the caller. The Windows
  path is the same code as before. The four `Skip`s are gone from the shared tests.
- **GTK initialization** (`EngineBitmaps.EnsureInitialized`, called by `PdfWrapperCreator.GetPdfWrapper`): initializing on the calling thread is not enough. GDK on Windows needs an
  STA thread (`OleInitialize`), and the main thread of a console application is MTA, so a console that created the wrapper (even with an `Application.Init()` on that thread) died with
  "COM runtime already initialized on the main thread with an incompatible apartment model ... OleInitialize failed". The library now initializes GTK once per process: on the calling
  thread when it is STA (or not Windows), otherwise on a dedicated STA background thread that stays alive. Afterwards any thread can create pixbuf-based `Image`s (verified below).
  **What the layer still has to do** (see the merge note below: the `Image` part is done): `Gtk.Drawing.Image`'s static constructor (`Application.Init()`) and `Application.Init` itself should do that on their own (marshal the one-time initialization to an STA thread on
  Windows), so that consumers that use `Gtk.Drawing` without `PdfWrapperCreator` are safe too. Until then, a console application that creates a `Bitmap` before the first wrapper must be `[STAThread]`.
- **Tests** (`PdfViewerLibrary.Gtk.Tests/ExportGtkTests.cs`): `GetBitmap` at 72 and 144 dpi against the engine `DibBitmap` (every third pixel, exact); `GetImage` pixels of an embedded 2x2 image;
  PNG save and decode (exact pixels, PNG signature); JPG quality (quality 5 is smaller than quality 95, the decoded quality 95 file is within a mean error of 6 of the engine render and closer than quality 5, the
  files decode as JPEG with the page size); one decodable JPG per page; HTML with jpg and png images; complex-mode HTML; PostScript print to file; text through the utility equals `ExportText` (as word sequences);
  the utility creates no form; every export from a thread-pool thread and from a plain `Thread` (14 tests; they do not exercise the STA-thread path, because the test attribute has already initialized GTK; the console check below does).
- **`ExportJpg` encodes with the engine's managed `JpegEncoder`** (review fix; decision 3), straight from the `DibBitmap`, as `ExportHtml` and the PostScript export do: the same bytes on every OS, no dependence on the gdk-pixbuf JPEG saver. (The first version of Phase 5 went through `Gtk.Drawing` `Image.Save` with `EncoderParameters`, which honoured the quality but contradicted decision 3.) The Windows build still uses GDI+.
- **The GTK initialization thread pumps messages** (review fix). It was first parked with `Thread.Sleep(Timeout.Infinite)`. GDK creates a `GdkDisplayChange` and an `IME` window on the thread that initializes it, and a parked thread never answered them: `SendMessageTimeout(WM_NULL)` timed out after 3 s, so a broadcast `SendMessage` without timeout blocked on the process, `WM_QUERYENDSESSION` saw it as not responding, and `WM_DISPLAYCHANGE` was lost. The thread now runs a `GetMessage`/`DispatchMessage` loop, and is not started when GTK already has a display (`Gdk.Display.Default`; checking `Application.App` would run `Application`'s static constructor, which initializes on the calling thread). Verified with the console check (all four process windows answer in under 5 ms). Durable fix in Gtk4.Windows.Forms: `docs/EMULATION-GAPS.md` section 2.9.
- **`PdfToTextUtility` on GTK differs from Windows** in error cases: an encrypted PDF throws `SecurityException` (Windows shows the password dialog); a missing or damaged file throws (on Windows `LoadPdf` fails silently and the call hangs until the timeout, forever with timeout 0, a pre-existing Windows problem). The `TimeoutException` branch has no test yet.
- **Console check (manual, not a test):** a throw-away console application (not committed) referencing `PdfViewerLibrary.Gtk`, which creates the wrapper on a thread-pool thread first thing, exports JPG, renders
  a bitmap, extracts text and converts to files. Before the STA thread it crashed the host on Windows; with it it ran to completion on Windows and in WSL Ubuntu. It cannot be an xUnit test: GTK is already
  initialized by the test framework in that process.
- **Not covered:** macOS; printing on GTK to a named printer through CUPS (Linux/macOS). On Windows the GTK build prints to "Microsoft Print to PDF" by name since wave 7. WinForms prints end to end through "Microsoft Print to PDF" (GDI path).

#### Merge of Phases 4 and 5 (date 2026-12-19)

- `xplat/phase4`, then `xplat/phase5`, merged into `xplat/integration` with no conflicts. The layer branch `xplat/p4-layer` merged into `gtk4` of Gtk4.Windows.Forms (`643f6998`).
- `Gtk.*` 1.4.2464.26354 (Drawing, Windows.Forms.Base, Resources.Extensions, FormsDesigner, Automation, Automation.Xunit) repacked from `gtk4` `643f6998`, the same sources as the Phase 4 packages.
- Tests on the merged tree:
  - Windows: `PdfViewerLibrary.Gtk.Tests` 530 passed, 2 skipped; `PdfViewerLibrary.Test` (net10.0-windows) 572 passed; engine tests (net10.0) 4527 passed, 4 skipped.
  - Linux (WSL): `PdfViewerLibrary.Gtk.Tests` 530 passed, 2 skipped.
  - `PdfViewer.Gtk.Reference` builds on both OSes. On Linux it stays up until the timeout.
- **Correction to the Phase 5 note on the layer:** `Gtk.Drawing.Image` no longer has the static constructor that called `Application.Init()` (removed in the layer during Phase 4). Creating a `Bitmap` on an MTA thread no longer initializes GTK. What remains for the layer is `Application.Init` itself (EMULATION-GAPS 2.9).
- **Linux build notes:**
  - `Directory.NuGet.props` sets `NuGetPackageRoot` to `$(HOME)/.nuget/packages/` when it is empty. With `NUGET_PACKAGES` pointing elsewhere, the `Gtk.Windows.Forms.Base` build props import is skipped, and the build fails with CS0433 on `ComponentResourceManager`. Use the default package folder.
  - `PdfViewer.Gtk.Reference.csproj` imported `Net4x.NuGetUtility` on Linux, where its host hangs in `-Prepare`. Since `aba46d3` the import is Windows-only and no `-p:NuGetUtilityVersion=0.0.0-skip` is needed.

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

#### Phase 6 results (date 2026-12-19, branch `xplat/phase6`)

Done in this phase: the package README (`PdfViewerLibrary.Gtk/README.md`, packed), the GTK section of `CLAUDE.md`, the CI note below, the pack and
the consumer check. The tests and the sample already existed from Phases 3 to 5.

**Pack.** `dotnet build PdfViewerLibrary.Gtk/PdfViewerLibrary.Gtk.csproj -c Release -p:SolutionDir=<worktree>/` (restore first) on Windows gave
`Net4x.PdfViewerLibrary.Gtk.3.0.0.26353.nupkg` (0 errors, 19 warnings: CS0436 type conflicts with the layer, CA1416, CA2200). It contains `lib/net10.0/PdfViewerLibrary.Gtk.dll`,
`PdfViewerLibrary.Engine.dll`, the satellite assemblies and `README.md`, and depends on `Gtk.Drawing`, `Gtk.Windows.Forms.Base` and `Gtk.Resources.Extensions` `>= 1.4.2464.26354`,
`Net4x.InputBoxLibrary.Gtk` 2.0.0.26350 (floating: the newest on nuget.org), `Net4x.WindowsFormsLibrary.Gtk` 2.0.0.26352, `Net4x.UtilityLibrary` and
`System.Configuration.ConfigurationManager`. It was copied into `C:\CommonLibrary\Packages`. The same build on Linux (WSL) also packs (0 errors).
Note: a `ProjectReference` build of the library from the sample or the tests deletes the freshly packed nupkg from the worktree's `Packages/` (Net4x.CleanCache): the copy there was
deleted by the test run and restored from the central feed.

**Correction (w4-docs, 2026-12-19).** The package that this phase put in `C:\CommonLibrary\Packages` did not stay there: it was overwritten by a pack at the same version (`3.0.0.26353`) made from the main checkout, which carried the old README. The Phase 6 result therefore did not describe what the feed held. The package was packed again from the merged tree (see "Repack of the package"
below). Other corrections to this section: the Linux `PdfViewerLibrary.Gtk.Tests` result (526 passed, 4 failed, Broadway) was superseded by the merge run (629 passed, 2 skipped, 0 failed, twice); the `node.exe` condition and the engine
figures are in the next section.

**Consumer check (throw-away, not committed).** A project outside the repository with a `NuGet.config` pointing at the local feed and nothing but
`<PackageReference Include="Net4x.PdfViewerLibrary.Gtk" Version="3.0.0.26353" />`, the sample's `Program.cs` and `App.config`:
- Windows: `dotnet build -c Release` 0 warnings, 0 errors (the package restores `Net4x.Configuration.Library` transitively); `PdfViewer.Gtk.Consumer.exe stampeFineGiornata.pdf` stayed up until
  the 20 s timeout (exit 124), no exception in the output.
- Linux (WSL, package packed on Linux): `dotnet build -c Release` 0 errors; `dotnet PdfViewer.Gtk.Consumer.dll <pdf>` stayed up until the 20 s timeout, no "exception" in the log. Only
  that the process starts and stays up was checked. I did not look at the window.

**Suites, run once more on the Phase 6 tree** (the code is the one of `xplat/integration`; this phase changed only the README, `CLAUDE.md` and this plan):

| Suite | Windows | Linux (WSL Ubuntu) |
|---|---|---|
| `PdfViewerLibrary.Gtk.Tests` | 530 passed, 2 skipped, 0 failed | **Environment-blocked, see below**: 526 passed, 2 skipped, 4 failed under Broadway; not a pass |
| `PdfViewerLibrary.Test` (`net10.0-windows`) | 572 passed, 0 failed | n/a (Windows only) |
| `PdfViewerLibrary.Engine.Tests` (`net10.0`) | 4527 passed, 4 skipped, 0 failed | 4504 passed, 21 skipped, 0 failed (ICU needed: see below) |
| `PdfViewer.Gtk.Reference` build | 0 errors | 0 errors (at that time with `-p:NuGetUtilityVersion=0.0.0-skip`, no longer needed) |

The layer suites (`Gtk.Drawing.Tests`, `Gtk.Windows.Forms.Tests`) were not re-run: the layer did not change since the merge run (`gtk4` `643f6998`: 1334 and 3053 passed on Windows).

- **Windows** ran with the session unlocked at 05:55 (`LogonUI.exe` absent when the runs started; it was running again at 06:38, after the Windows runs had finished at 06:13).
- **Linux engine tests** pass only with ICU. The first run used invariant globalization, as the Gtk run does, and failed 13 tests: the SaslPrep and NFKC tests (the documented ICU requirement) and a few corpus tests (page rendering, text content, evaluator) whose cause I did not examine. With the user-space ICU in `~/icu/lib` (`LD_LIBRARY_PATH`) and no invariant mode: 0 failed. The 21 skips (Windows: 4) were not examined.
- **Linux `PdfViewerLibrary.Gtk.Tests` could not be completed cleanly in this session.** The first run (WSLg) was started at 06:00 and stood still (testhost idle at 0% CPU) for 17 minutes, so I killed it. Then the WSLg compositor (`weston`) crashed twice with signal 11 (06:40 and 06:42, see `/mnt/wslg/stderr.log`; the WSL VM had restarted at 06:38) while the Windows session was locked, and the test host died with it. Repeated WSLg runs failed 2 to 5 tests, different ones each time, and one aborted the host. With a headless Broadway display (`gtk4-broadwayd :5`, `GDK_BACKEND=broadway`; `xvfb` is not installed) the whole suite ran: **526 passed, 2 skipped, 4 failed**: `PdfViewerControlTests` and `ManagedPdfViewerControlTests` `SettingAFieldValueThroughForm_RendersTheCurrentPageAgain` and `ResettingTheForm_RendersTheCurrentPageOnce`, which compare `DrawnDarkPixels(pageView)` and got 0 (the page view capture is blank). The same four passed in the merge run of 2026-12-19 (530 passed under a working WSLg), on identical library code, so I treat them as caused by the display and not as a regression, but **this is unverified**: re-run them on a healthy Linux desktop or under `xvfb-run` before relying on the Linux result. The Linux screenshot baselines (`page-view-linux`) passed under Broadway.
- The Windows run of the same tests passed, so the Windows result stands.

**Exit criteria of every phase, with evidence.** "Met" means that the evidence was produced and checked; the sources are the "results" sections above and the runs of this phase.

| Phase | Criterion | Status | Evidence and limits |
|---|---|---|---|
| 0 | Compile-error list, resx answer and bridge timing written in the plan; Phases 3-5 re-estimated | **Met** | "Phase 0 findings" (43 errors listed by root cause, the resx answer, the timings table, the re-estimate). The 1:1 paint cost of the bridge was extrapolated in Phase 0 and later measured (`BridgePaintCostTests`, wave 5): about 1-2 ms per 1:1 paint. |
| 1 | Engine tests pass on `net10.0` on Windows and Linux with the same reference outputs; Windows TFMs unchanged and passing | **Met, with the ICU condition** | Windows `net10.0` 4527 passed, 4 skipped, 0 failed (also after the merge of the w4 tracks); `net8.0-windows` 4554 passed, 4 skipped; Linux 4504 passed, 21 skipped, 0 failed, with ICU (`LD_LIBRARY_PATH` to a user-space ICU, no invariant mode). Without ICU 13 tests fail (documented requirement). Limits: the the Linux engine suite was re-run at `050a86f` (4504 passed / 21 skipped / 0 failed) and the 21 Linux skips were examined, all environment skips (see "Wave 5 follow-ups"); the pdf.js harness tests skipped or failed when WSL put `node.exe` on `PATH` until `PdfJsHarness.FindNode` was changed to look only for `node` off Windows (`fea7a5f`, merged). |
| 2 | Full `PdfViewerLibrary.Tests` passes on `net10.0-windows`; the library has no GTK preprocessor condition outside `Platform/` | **Met** | Branch `xplat/w4-seam`: grep for `#if`/`#elif` with GTK in `PdfViewerLibrary` and `PdfViewerLibrary.Gtk` finds only `Platform/PlatformServices.cs:36` (`PlatformServices.Create()`, allowed). Windows full suite: 575 passed, 1 skipped (`FormCorpusUiTests`), 0 failed. The former spots (`FormFieldEditor`, `PdfViewerControl`, `PdfToTextUtilityInternal`, `EngineBitmaps`, `ManagedRendering`, `PdfWrapper`) now use `IPlatformServices` or per-platform files. |
| 3 | The package builds on Windows and on Linux with `dotnet build` (no MSBuild or VS) | **Met** | Windows and Linux builds and packs of this phase: 0 errors. |
| 4 | The sample opens, renders, scrolls, zooms (with the rubber band), searches, follows links, shows the outline and thumbnails, exports JPG and text, and prints, on Windows and Linux | **Met, with limits** | Per the Phase 4 table: opens, renders, scrolls, zooms, searches, outline, thumbnails, exports verified; the rubber band is reachable through the toolbar "Zoom area" button (branch `xplat/w6-zoomrect`) and tested through the button and the pointer events; link following is tested through the pointer events of the page view; printing: the WinForms build prints end to end through "Microsoft Print to PDF" (GDI path); the GTK build prints to a PDF file through the layer's export and, since wave 7, to "Microsoft Print to PDF" by name (the driver's file dialog is answered by the test); no physical printer, no CUPS printer. The user ran `PdfViewer.Gtk.Reference` on Windows and on Linux and found it good (visual check done). Linux evidence of the UI tests is from the Phase 4 run and the wave 5 audit (see below).
| 5 | The platform-neutral functional tests pass in the GTK test project | **Met** | Windows 629 passed, 2 skipped, 0 failed; Linux (Broadway, ICU) 629 passed, 2 skipped, 0 failed in two runs after the merge of the w4 tracks. The Phase 6 run had 4 render-count failures under Broadway; they were test-harness captures (`DrawToBitmap`), fixed by `Ui.Capture`. |
| 6 | Both test suites pass on Windows and Linux, and the package and the sample are published to the local `Packages/` feed | **Partly met** | Windows: `PdfViewerLibrary.Gtk.Tests` 639 passed, 3 skipped, `PdfViewerLibrary.Test` 598 passed, 1 skipped (w7 audit, last section). Linux: `PdfViewerLibrary.Gtk.Tests` passes under Broadway twice after the merge of the w4 tracks (see that section); run under `xvfb` in the w7 audit (see the last section), not under a healthy WSLg, the Linux engine suite was re-run at `050a86f` (see "Wave 5 follow-ups"). The package in `C:\CommonLibrary\Packages` was repacked from the merged tree (see "Repack of the package"); the earlier copy had been overwritten. The sample is not a package (`GeneratePackageOnBuild` is false); it builds on both OSes and a consumer with a plain `PackageReference` builds and starts on both. CI, README and `CLAUDE.md` are done. macOS: untested. |

##### CI note

**Update (2026-12-19):** the repository moved to GitHub (`pieroviano/PdfViewerLibrary`, default branch `main`), and `.github/workflows/build-and-test.yml` now runs on
`windows-latest`, `ubuntu-latest` and `macos-latest`. It builds the `Gtk.*` packages from `gtksharp4/Gtk4.Windows.Forms` (branch `gtk4`) into `Packages/` at
`GtkWindowsFormsMinBuild`, and restores `Net4x.InputBoxLibrary.*` / `Net4x.WindowsFormsLibrary.Gtk` from nuget.org (the newest published build, 2.0.0.26350;
InputBoxLibrary is not public). Windows runs the WinForms, GTK and engine suites; Linux the GTK suite under xvfb and the engine suite; macOS builds and runs the engine suite
(the GTK UI suite needs the process main thread, which vstest owns). The text below is the earlier note, kept for the commands.

PdfViewerLibrary was hosted on Bitbucket and had no CI. No pipeline was added then: the jobs need an interactive desktop on Windows (a locked or service session fails with "A generic error occurred in GDI+"),
a Linux host with GTK 4, and a feed with the `Gtk.*` packages that are not published yet. Commands that a job must run (from the repository root, after `git submodule update --init PdfEngine/external/pdf.js`
for the engine tests):

Both jobs, first: create `Packages/` and copy the `Gtk.*` 1.4.2464.26354, `Net4x.InputBoxLibrary.BaseTypes`/`.Common` and `Net4x.WindowsFormsLibrary.Gtk` 2.0.0.26352 nupkgs into it (until they are published; `NuGet.config` restores from it), then
`dotnet restore PdfViewerLibrary.Gtk.Tests/PdfViewerLibrary.Gtk.Tests.csproj PdfViewer.Gtk/PdfViewer.Gtk.Reference.csproj`.

Windows (self-hosted runner with an unlocked interactive session, .NET 10 SDK, Visual Studio build tools for the Windows package):
```
dotnet test PdfViewerLibrary.Gtk.Tests/PdfViewerLibrary.Gtk.Tests.csproj -p:GeneratePackageOnBuild=false
dotnet test PdfViewerLibrary.Test/PdfViewerLibrary.Tests.csproj -f net10.0-windows -p:GeneratePackageOnBuild=false
dotnet test PdfEngine/tests/PdfViewerLibrary.Engine.Tests -f net10.0
dotnet build PdfViewer.Gtk/PdfViewer.Gtk.Reference.csproj -c Release -p:GeneratePackageOnBuild=false
dotnet build PdfViewerLibrary.Gtk/PdfViewerLibrary.Gtk.csproj -c Release -p:SolutionDir=%CD%\     (packs into Packages/)
```
plus the MSBuild steps of `CLAUDE.md` for the multi-target Windows package. Restore again after a build (NuGetUtility deletes packages from the global cache), and do not commit the
`Directory.NuGet.props`/`Directory.Build.*` rewrites.

Linux (Ubuntu, .NET 10 SDK on `PATH`, build from a Linux file system):
```
sudo apt-get install -y --no-install-recommends libgtk-4-1 libicu-dev xvfb      # libicu is mandatory: no invariant globalization
export DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=false GDK_BACKEND=x11 GSK_RENDERER=cairo
xvfb-run -a dotnet test PdfViewerLibrary.Gtk.Tests/PdfViewerLibrary.Gtk.Tests.csproj -p:SolutionDir=$PWD/ -p:GeneratePackageOnBuild=false
dotnet test PdfEngine/tests/PdfViewerLibrary.Engine.Tests -f net10.0
dotnet build PdfViewer.Gtk/PdfViewer.Gtk.Reference.csproj -c Release -p:SolutionDir=$PWD/
dotnet build PdfViewerLibrary.Gtk/PdfViewerLibrary.Gtk.csproj -c Release -p:SolutionDir=$PWD/
```
Keep the default NuGet package folder (not `NUGET_PACKAGES`). The Linux screenshot baselines were recorded under WSLg and pass under Broadway and under `xvfb` (the page-view capture is sized to the baseline area, see "Wave 5 audit"). macOS: build only (`brew install gtk4`, `dotnet build PdfViewerLibrary.Gtk/PdfViewerLibrary.Gtk.csproj`), untested. On Bitbucket Pipelines the Linux job is
a normal Docker step (image with the .NET 10 SDK), the Windows job needs a self-hosted Windows runner.

**Gtk4.Windows.Forms CI** (`.github/workflows/build-and-test.yml`, read, not run). It runs on `windows-latest`, `ubuntu-latest` and `macos-latest`: it restores and builds `Gtk.Windows.Forms.GitHub.sln`
(Linux and macOS use `Gtk.Windows.Forms.NonWindows.slnf`), installs `libgtk-4-1` and `xvfb` on Ubuntu, and runs `Gtk.Drawing.Tests`, `Gtk.Windows.Forms.Tests`, `Gtk.Windows.FormsDesigner.Tests`,
`ResxProcessor.Tests`, `AutoClosingMessageBox.Tests` and `Gtk.Windows.Forms.Automation.Tests` (the last is skipped on macOS) under `xvfb-run` with the X11 backend. So the layer code that Phases 3 to 5 changed (Drawing,
Forms, printing, Padding converter) is covered by the two main suites on Ubuntu. Gaps, recorded as open issues, nothing pushed:
- The workflow triggers only on pushes and pull requests to `main`. The layer work is on `gtk4`, so the commits of Phases 3 to 5 have never run in CI.
- No job restores or tests `PdfViewerLibrary.Gtk.Tests` against the layer, and none packs: the pack-time checks (the `Gtk.Resources.Extensions` dependency in the nuspec) are not exercised.
- `ubuntu-latest` has ICU, so the 20 no-ICU failures seen under WSL should not appear there; the layout tests that also fail on the base in WSL (`ListViewRowRendering` ScrollArea, TextBox and RichTextBox layout) may
  fail under `xvfb`. Unknown until the workflow runs.

## Estimate and risks

About **15–22 weeks**, re-estimated after Phase 0 (see "Phase 0 findings"). Phase 4 dominates and depends on how many Gtk4.Windows.Forms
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

## Form UI tests on GTK (branch `xplat/w4-formsui`, 2026-12-19)

`FormCorpusUiTests`, `FormFillingUiTests`, `FormHitTesterTests` and `FormSaveUiTests` are no longer excluded from `PdfViewerLibrary.Gtk.Tests`: they are linked from `PdfViewerLibrary.Test`
and use the GTK `Ui` (through `Ui.Capture`, `Ui.Pump`, `Ui.PumpUntil`) with small `#if GTK` helpers in the shared files. The pointer and key events are raised by reflection on `Control.OnMouse*`/`OnKeyDown`
(as in the Windows version), so no `SendKeys` or HWND message is involved. Differences found and how they were handled:

- `Page.DrawToBitmap` -> `Ui.Capture` (`Snapshot` helper). `TextBox.AcceptsReturn`/`UseSystemPasswordChar` do not exist on the layer: the assertions use `PasswordChar` (and skip `AcceptsReturn`, as `FormFieldEditor` does).
- Layer gaps: `Control.Cursor` is `null` for the default cursor (the helper maps it to `Cursors.Default`); `ListBox.SelectedItems`/`SelectedIndices` recurse without end while an item is selected (stack overflow, kills the host):
  `FormFieldEditor.Apply` now reads the selection with `GetSelected(i)` (same result on WinForms) and the tests do the same; `CheckBox.CheckedChanged` is raised only while the control is visible
  (`FormSaveOptionsDialog.Flatten` now refreshes the enabled state itself); `TextBox.Text` is truncated to `MaxLength` on assignment (the test clears `MaxLength` to reach the refusal of the form API).
- Platform difference, not a layer gap: the atomic save replaces the file by renaming a temporary one, so a read-only file does not make the save fail on Linux. The three failing-save tests make the folder unwritable there (`BlockWrites`).
- Results: Linux (WSL, Broadway, ICU): 87 form tests pass; the whole project in two runs: 614 passed, 3 failed, 2 skipped, then 613 passed, 4 failed, 2 skipped, the failures being the known blank-capture render-count tests
  (`SettingAFieldValueThroughForm_RendersTheCurrentPageAgain`, `ResettingTheForm_RendersTheCurrentPageOnce`, in `PdfViewerControlTests` and `ManagedPdfViewerControlTests`). Windows: 617 passed, 2 skipped, 0 failed.

## Merge of the w4 tracks (2026-12-19)

`xplat/w4-gtktests`, `xplat/w4-seam` and `xplat/w4-formsui` were merged into `xplat/integration` in that order, with no conflicts; the layer branch `xplat/w4-layer`
(GTK initialization from any Windows thread, CI on `gtk4`) was merged into `gtk4` of Gtk4.Windows.Forms (not repacked: PdfViewerLibrary still uses the `Gtk.*` 26354 packages).
After the merge, grep for `#if`/`#elif` with GTK in `PdfViewerLibrary` and `PdfViewerLibrary.Gtk` finds only `Platform/PlatformServices.cs`.

| Suite | Windows (session unlocked) | Linux (WSL Ubuntu, Broadway, ICU, Debug) |
|---|---|---|
| `PdfViewerLibrary.Gtk.Tests` | 629 passed, 2 skipped, 0 failed | two runs: 629 passed, 2 skipped, 0 failed each |
| `PdfViewerLibrary.Test` (`net10.0-windows`) | 582 passed, 0 failed | n/a |
| `PdfViewerLibrary.Engine.Tests` (`net10.0`) | 4527 passed, 4 skipped, 0 failed | not re-run |

The four render-count tests that failed under Broadway now pass: they capture through `Ui.Capture` instead of `DrawToBitmap`, which on GTK could render a stale, blank node.

Findings recorded by the tracks:
- **Pointer-path mouse handling on GTK was broken before `xplat/w4-gtktests`.** `GtkPlatformServices.FindViewers` did not walk `SplitContainer.Panel1/Panel2` or `TabControl.TabPages`
  (whose `Controls` are empty on the layer), so `SubscribeMouseEvents` found no `PageViewer` and link following and the other `HookManager_*` handlers never ran through real pointer events.
  The unsubscription matched with a `Parent` walk that has the same gap, so the handlers were never detached (a leak); it now uses the same walk. Both are tested.
- **Rubber-band zoom was dead code on both builds until the w6-zoomrect branch added the toolbar button** (now reachable; see the Phase 4 table). `_cursorStatus` (`PdfViewerControl`) and `_pageViewerCursorStatus` (`PageViewer`) have been `readonly` and fixed to `Move`
  since the first commits that have them; nothing assigns `Zoom`. `DrawRubberFrame` and the Zoom branches are reached only by the reflection-based tests.
- Layer gaps found by the form UI tests, open in Gtk4.Windows.Forms: `ListBox.SelectedItems`/`SelectedIndices` recurse (stack overflow; worked around in `FormFieldEditor.Apply`),
  `CheckBox.CheckedChanged` is raised only while visible, `Control.Cursor` is `null` by default, `TextBox.Text` is truncated to `MaxLength`, no `TextBox.AcceptsReturn`/`UseSystemPasswordChar`.
- Open: a rare link-test timeout seen under WSLg in review (about 2 in 21 batch runs) was not reproduced and has no known cause; the failure message now reports the page right after the click.
  (Resolved by `xplat/w5-pdfv`: `TestRecognizePdf` on GTK no longer waits a fixed 4 s, see "Wave 5 follow-ups".) The layer's default GApplication id is shared by every app (a second process times out in `Register`),
  and `ViewerHostingFunctionalTests` of the layer fail intermittently under Broadway.

## Wave 5 follow-ups (branch `xplat/w5-pdfv`, 2026-12-19)

- **`TestRecognizePdf` on GTK no longer sleeps 4 s.** `PdfToTextUtilityInternal.ExtractText` counts its running workers and exposes `internal static bool WaitForWorkers(int timeOut)`; the two time-out tests wait on it (120 s bound) before the file goes away. The old fixed `Thread.Sleep(4000)` never covered the worker: the abandoned GTK worker took 9-10 s to end on Linux and 15-22 s on Windows in the review runs, so the file was deleted while the worker was still reading it.
  The Windows path (`RecognizeWithViewer`) is untouched. Windows `PdfViewerLibrary.Tests` `net10.0-windows`, `TestRecognizePdf`: 3 passed.
- **Skipped engine tests, Linux (net10.0, ICU, WSL): 21; Windows: 4.** The four on Windows are the generators, skipped on both: `AnnotationCompareReportTests.WriteComparisonTable` (`[Fact(Skip)]`; set `PDFENGINE_WRITE_ANNOTATION_COMPARE=1` after removing it),
  `FormsCorpusTests.RegenerateFormsJson` (`PDFENGINE_GENERATE_FORMS_JSON=1`), `PdfJsHarnessTests.ExportFormFixtures` (`PDFENGINE_EXPORT_FORM_FIXTURES`), `FormFuzzTests.FormFuzzCampaign` (`PDFENGINE_FUZZ_FORM_ITERATIONS`).
  The 17 more on Linux are environment, not probe bugs, and are correct skips:
  - 10 in `PdfJsHarnessTests` (`CheckScriptReadsAFixtureAndReportsItsFieldValues`, `CheckScriptFailsOnACorruptedChoiceAppearanceStream`, `CheckScriptAcceptsAnIncrementalFileThatRedefinesAnIndirectLength`, `CheckScriptFailsOnABogusStartXref`,
    `CheckScriptReportsAnErrorForAFileThatIsNotAPdf`, `SaveScriptSetsAStringCheckBoxValueOnlyOnTheMatchingExportValue`, `SaveScriptWritesValuesAndAppearancesThatCheckReadsBack`,
    `CheckScriptStillFailsWhenTheRedefinedIndirectLengthIsWrongForItsRevision`, `CheckScriptFailsOnAWrongStreamLength`, `CheckScriptFailsOnACorruptedAppearanceStream`): "pdf.js harness unavailable: node was not found". WSL Ubuntu here has no node
    (`command -v node` is empty, and `/mnt/c` is off PATH on purpose). The probe is right; installing Node >= 22.15 in WSL would run them.
  - 7 in `SubstituteFontTests` (`NonEmbeddedStandardFontPagesMatchTheReference`, `NonEmbeddedTextAboveTheHintingLimitKeepsTheInstalledFont`, `StandardFontsMapToTheMatchingWindowsFamilies`, `SymbolAndDingbatsKeepTheFoxitFonts`: `arial.ttf` not installed;
    `NonEmbeddedCjkTextAboveTheHintingLimitIsStillDrawn`, `NonEmbeddedGbkNamedFontDrawsTheChineseTextWithAnInstalledCjkFont`, `NonEmbeddedCjkCidFontsAreDrawnEvenThoughTheReferenceDrawsNothing`: `simsun.ttc` not installed): "these tests are calibrated with the Windows system fonts".
- **Bridge paint cost** measured: see the Phase 0 findings (1:1 about 1-2 ms on Windows and Linux; scaled about 60-140 ms per paint across runs).
- **`PdfViewerLibrary.Gtk/README.md`**: the rubber band entry now says that the zoom rectangle mode cannot be entered in the product (pre-existing dead code, pending the user's decision), instead of describing the overlay as reachable.
- **Wave 4 audit results** (at `050a86f`): Linux GTK suite (`PdfViewerLibrary.Gtk.Tests`, Broadway, ICU) 629 passed / 2 skipped / 0 failed; Linux engine suite 4504 passed / 21 skipped / 0 failed. Layer suites (Gtk4.Windows.Forms `gtk4`, Linux with ICU):
  Drawing 1334 passed / 0 failed; Forms 3052 passed / 22 skipped / 3 failed, all 3 in `ViewerHostingFunctionalTests` (the intermittent Broadway tests already listed as open above).
- **Results on `xplat/w5-pdfv`** (adds `BridgePaintCostTests`): `PdfViewerLibrary.Gtk.Tests` Windows 630 passed / 2 skipped / 0 failed; Linux (Broadway) 630 / 2 / 0; Windows engine `net10.0` 4527 / 4 / 0; Linux engine 4504 / 21 / 0.
  The Windows run was made while `LogonUI.exe` was listed by `tasklist`; the Gtk suite passed all the same, but the session state was not verified otherwise.

## Final status of Phase 6 and of the phase exit criteria (branch `xplat/w4-docs`, 2026-12-19)

Docs changed in this branch: `PdfViewerLibrary.Gtk/README.md` (`RenderPage(IntPtr, ...)` does not throw, the handle is ignored; only `DrawPageHdc`, `FitToWidth(IntPtr)` and `FitToHeight(IntPtr)` throw. The
`Net4x.InputBoxLibrary.Gtk` requirement is the 2.0.0.26350 of the nuspec, from nuget.org. The Linux row says what was run), the GTK section of `CLAUDE.md` (invariant globalization only for the GTK UI suite on a host
without ICU; the engine suite needs ICU through `LD_LIBRARY_PATH`; Broadway is the headless option used here).

Evidence per phase, after the merge of the w4 tracks and this branch:

| Phase | Status | Evidence |
|---|---|---|
| 0 | Met | Findings section of the plan. |
| 1 | Met, with the ICU condition | Windows `net10.0` 4527 passed / 4 skipped; `net8.0-windows` 4554 passed / 4 skipped; Linux 4504 passed / 21 skipped with ICU. Linux engine suite re-run at `050a86f`: 4504 passed / 21 skipped (skip list in "Wave 5 follow-ups"). |
| 2 | Met, with the criterion amended | The amended criterion (no GTK condition outside `Platform/`, the one allowed spot being `PlatformServices.Create()`; type differences split by file; behaviour through `IPlatformServices`) is merged with `xplat/w4-seam`. grep finds only `Platform/PlatformServices.cs:36`. Windows suite 582 passed. |
| 3 | Met | Windows and Linux `dotnet build` and pack, 0 errors. |
| 4 | Met, with limits | Everything was verified as in the Phase 4 table. The rubber band is drawn through the toolbar "Zoom area" button. WinForms prints end to end to "Microsoft Print to PDF"; GTK prints through export and, since wave 7, to "Microsoft Print to PDF" by name. No physical printer, no CUPS printer. The user checked the sample window visually on Windows and Linux (see the last section). |
| 5 | Met | 629 passed on Windows and on Linux (Broadway). |
| 6 | Partly met | Suites pass on Windows and Linux (Broadway and, since the w7 audit, `xvfb`). Not covered: macOS, a physical printer, a named CUPS printer (Linux/macOS). The Windows consumer run below was made while `LogonUI.exe` was running (locked session): it shows only that the process starts and stays up. |


### Repack of the package

`Net4x.PdfViewerLibrary.Gtk` was packed again from the `xplat/w4-docs` tree (the merged `xplat/integration` plus the two doc commits), Release, `dotnet build PdfViewerLibrary.Gtk/PdfViewerLibrary.Gtk.csproj -c Release
-p:SolutionDir=<worktree>/` run top-level and last (0 errors, 19 warnings).

- Version `3.0.0.26353`. SHA256 of the `.nupkg`: `34faee3e183c328e5bf6b9e5f863eeb689a92f41e380a58b3f3034ee6ef22617` (2234152 bytes).
- Nuspec checked after unzipping: depends on `Gtk.Drawing`, `Gtk.Resources.Extensions` and `Gtk.Windows.Forms.Base` `>= 1.4.2464.26354`, `Net4x.InputBoxLibrary.Gtk` 2.0.0.26350, `Net4x.WindowsFormsLibrary.Gtk` 2.0.0.26352,
  `Net4x.UtilityLibrary` 1.5.1.26350, `System.Configuration.ConfigurationManager` 10.0.16. `README.md` in the package is byte-identical to the new one in the tree.
- Dedicated scratch feed (not overwritten by other builds): `C:\Users\PieroViano\AppData\Local\Temp\claude\s\884391994699\scratchpad\w4-feed` (nupkg and snupkg).
- Consumer check (throw-away project, `PackageReference` only, package source mapping: the package from the scratch feed, `Gtk.*`, `Net4x.InputBoxLibrary.BaseTypes/Common` and `Net4x.WindowsFormsLibrary.Gtk` from
  `C:\CommonLibrary\Packages`, the rest from nuget.org; the restored package's content hash equals the scratch nupkg's): Windows `dotnet build -c Release` 0 warnings, 0 errors, the sample `Program.cs` ran until the 20 s timeout
  (exit 124), no exception in the output (session locked, see above). Linux (WSL Ubuntu, Broadway): 0 warnings, 0 errors, same behaviour, no exception. Nobody looked at the window (superseded: see Wave 5 audit, the user checked it).
- Central feed: `C:\CommonLibrary\Packages\Net4x.PdfViewerLibrary.Gtk.3.0.0.26353.nupkg` held a different file (SHA256 `ee0e0596a4e70b0d9b1c6f62638c65ac9a2fd597b2f431c9e069f7795d42bb0d`, 2274814 bytes, written 09:01, older
  than this pack at 09:59), so it was replaced by the new one (and the `.snupkg`); the old pair is in `...\scratchpad\w4-feed-backup-central`. The version number is the same; at that time the cache was cleared by hand, but
  `Net4x.NuGetUtility` evicts the cached package on build, so a rebuild picks up the new file.
- The `Gtk.*` 26354 packages were not touched.

### Wave 5 (merged 2026-12-19)

Merged with `--no-ff`: `xplat/w5-pdfv` into `xplat/integration` (no conflicts; see "Wave 5 follow-ups"). In Gtk4.Windows.Forms, `xplat/w5-layerhost` and then `xplat/w5-layergaps` into `gtk4` (`5dc4e546`).
The only conflict was in `docs/EMULATION-GAPS.md` 2.9, and both additions were kept.
- `xplat/w5-layerhost` derives the GApplication id from the entry assembly and creates the application `NonUnique`, so a second process starts. A mapped form now resizes to the chrome it measures. The viewer hosting tests wait for the layout to settle.
- `xplat/w5-layergaps` fixes the five layer gaps listed in "Merge of the w4 tracks", with their review fixes: `ListBox.SelectedItems`/`SelectedIndices` no longer recurse, `CheckBox` events are raised when the box is not visible, `Control.Cursor` follows WinForms, `TextBox.MaxLength` limits user input only, and `UseSystemPasswordChar` and `AcceptsReturn` were added.

This closes the open items "shared GApplication id" and "intermittent `ViewerHostingFunctionalTests`" of that section for the layer.

| Suite (after the merges) | Windows (session unlocked) | Linux (WSL Ubuntu, Broadway, ICU, Debug) |
|---|---|---|
| `Gtk.Windows.Forms.Tests` (`gtk4` 5dc4e546) | 3089 passed, 22 skipped, 0 failed | 3089 passed, 22 skipped, 0 failed |
| `Gtk.Drawing.Tests` | 1334 passed, 0 failed | 1334 passed, 0 failed |
| `PdfViewerLibrary.Gtk.Tests` (`xplat/integration`) | 630 passed, 2 skipped, 0 failed | 627 passed, 3 skipped, 0 failed (the extra skip is `FormCorpusUiTests`: the pdf.js sources were not in the Linux copy) |
| `PdfViewerLibrary.Test` (`net10.0-windows`) | 582 passed, 0 failed | n/a |

Still to do (superseded: all items closed or re-recorded in "Wave 7"):
- **The layer is not repacked.** PdfViewerLibrary still restores the `Gtk.*` 1.4.2464.26354 packages, so none of the wave 5 layer fixes reach it yet, and the `FormFieldEditor.Apply` workaround for the ListBox recursion stays. The version number is the user's decision. After the repack, the consumer suites must be run against the new layer.
- **Open layer gaps:**
  - GTK selects the first row of a `ListBox` shown on a form.
  - `UseWaitCursor` is only stored.
  - `TextBox.MaxLength` defaults to 0, where WinForms uses 32767.
  - `AcceptsReturn` is tested only through reflection, not through a real key press.
  - `NonUnique` has no public opt-in API (only `GTK_WINFORMS_APPLICATION_UNIQUE=1`).
  - The edge cases of the application id sanitizer are untested: a first element over 255 characters gives an invalid id.
  - `xplat/w5-layerhost` added a UTF-8 BOM to three files.
- **Unchanged since wave 4:** the rubber-band zoom decision; the scaled bridge paint (about 60-140 ms); WSLg, `xvfb`, macOS and a physical printer are not covered; the pdf.js harness and Windows-font engine tests are skipped on Linux. (superseded: see Wave 5 audit; xvfb is now covered and the sample was checked)

## Printing through a real printer (branch `xplat/w6-print`, 2026-12-19)

Phase 4 exit row 4 said printing was verified only to a PDF file, with no real printer. The Windows machine has the "Microsoft Print to PDF" printer, so it is now exercised end to end (`PdfViewerLibrary.Test/PrintToPdfPrinterTests.cs`, shared by both builds; `[MicrosoftPrintToPdfFact]` skips with a reason when the printer is not installed, checked in the registry, so it skips on Linux and CI).

- **Finding on the WinForms build:** `WindowsPlatformServices.Print` sent the PostScript of the engine as a RAW job. "Microsoft Print to PDF" (an XPS/GDI driver, port `PORTPROMPT:`) silently discards it: `Print` returned `true`, no job stayed in the queue and no file was written. Fix: `Print` now goes through `PrintDocument` (page bitmaps at the printer resolution, 150 to 300 dpi, page at its physical size, landscape per page) when a file is named in the settings (`PrintToFile` with `PrintFileName`), or when the printer's driver does not accept PostScript. The driver is queried, not the name (review fix; a name heuristic broke when the printer was renamed): a printer DC is created and `ExtEscape(QUERYESCSUPPORT, POSTSCRIPT_PASSTHROUGH)` decides; GDI is the default when that cannot be determined. Only drivers that support PostScript passthrough keep the RAW path. `UsesGdiPrinting` has unit tests (name independence, file name, null settings). Not verified: a physical or PostScript printer (the Brother of this machine was not used).
- **Scope of the test:** it calls `PlatformServices.Current.Print`, not the control. The toolbar handles "Print to file" itself (it saves engine PostScript through a `SaveFileDialog`), so `PrintToFile` with `PrintFileName` is reachable only through the API; from the toolbar, "Microsoft Print to PDF" is `PrintToFile = false` and takes the GDI path with the driver's own "Save Print Output As" prompt, which is not covered end to end. If the user cancels that prompt, `StandardPrintController` treats it as a cancel and `Print` still returns `true`. The page range (`PrintRange`, `FromPage`, `ToPage`) is ignored by both Print paths (pre-existing): all pages print.
- **Duplication:** `PrintWithGdi`/`PrintPage` repeat the geometry of `GtkPlatformServices` (dpi clamp, landscape query, hard margins, shrink to fit). Not moved to a shared file: the GTK helpers are unit-tested and the change would touch the GTK package for no behaviour gain. Open as a cleanup.
- **Non-interactive:** `PrintToFile = true` with `PrintFileName` set to a temp `.pdf` produces no "Save Print Output As" dialog. The test prints on a background thread with a 60 s timeout, so a driver that prompts fails with a clear message instead of hanging.
- **Assertions (both builds):** the output exists, starts with `%PDF-`, reopens with the engine, has the page count of the document, and each page keeps the orientation of the source page (page 1 portrait, page 2 landscape). On the WinForms build the page size is also compared with the driver's paper size (1% + 2 units tolerance, rotated for landscape). The text of the output is not asserted: the WinForms path prints raster bitmaps, so the PDF has no extractable text.
- **GTK build:** the same test passes through `GtkPlatformServices.Print`, but it exercises the layer's print-to-file export, not the named printer. In `PrintDialog.RunPrint` (Gtk4.Windows.Forms) `PrintToFile` means `PrintOperationAction.Export` with `ExportFilename` (cairo's PDF export); `PrinterName` is never passed to the `GtkPrintSettings`, and there is no non-interactive route to a named printer without a layer change. Gap to file in Gtk4.Windows.Forms: map `PrinterName` to the `GtkPrintSettings` "printer" key and run `PrintOperationAction.Print`. The test comment says this. (Superseded in wave 7: the layer maps `PrinterName`; see "Wave 7".)
- **Results (Windows, unlocked session):** the new test passes on `PdfViewerLibrary.Test` -f net10.0-windows (full run 580 passed, 1 skipped, 0 failed) and on `PdfViewerLibrary.Gtk.Tests` (full run 626 passed, 3 skipped, 1 failed: `PdfViewerControlLinkTests.ClickingAGoToLink...` timed out waiting for page 2 under load from the concurrent workflow; it passes alone, and it is not touched by this change). Linux (WSL, Broadway): the new test is skipped; only that test was run there. The full Linux `Gtk.Tests` suite under Broadway was NOT run for this branch (still required before the final status). After the review fixes: `PdfViewerLibrary.Tests` -f net10.0-windows filter Print 9 passed; `PdfViewerLibrary.Gtk.Tests` filter Print 22 passed; `PdfViewerLibrary` builds for net40, net45, net6.0-windows, net8.0-windows and net10.0-windows (MSBuild Release).

## Wave 5 audit, xvfb and the visual check (branch `xplat/w7-pdfv`, 2026-12-19)

- **Visual check done.** The user ran `PdfViewer.Gtk.Reference` on Windows and on Linux and reported that it looks good. This closes "Nobody looked at the sample window".
- **Merges.** `xplat/w6-zoomrect` and `xplat/w6-print` were merged into this branch with `--no-ff`; the conflicts (Phase 4 and Phase 6 exit rows, the README rubber-band line) were resolved: the rubber band is reachable through the "Zoom area" button; printing goes through the GDI path on Windows (verified with "Microsoft Print to PDF") and through the layer's export to a PDF file on GTK until the layer maps `PrinterName` (being done in the layer).
- **Wave 5 audit at `426c711`** (the figures of the "Wave 5" table above: `Gtk.Windows.Forms.Tests` 3089 passed, 22 skipped, 0 failed and `Gtk.Drawing.Tests` 1334 passed on both Windows and Linux/Broadway; `PdfViewerLibrary.Gtk.Tests` 630 passed, 2 skipped on Windows and 627 passed, 3 skipped on Linux; `PdfViewerLibrary.Test` 582 passed on Windows).
- **xvfb.** It is installed in the WSL Ubuntu and is now the preferred Linux display (`GDK_BACKEND=x11`, `dbus-run-session -- xvfb-run -a -s "-screen 0 1920x1080x24"`). At `426c711` the suite failed under it in one test: `PageViewerPaintTests.TheRenderedPage_MatchesTheBaselineOfThisOperatingSystem` captured 652x584 where the baseline is 654x584. Cause: with no window manager the layer maps the form with a window 2 px wider than its client area (`Size` 1000, `ClientSize` 998 for a requested client of 1000), so the page view lost 2 px. Setting `ClientSize` again does not fix it. The test now resizes the form until the page view is the baseline area (654x584) before the capture, so the capture has the same size on every backend; the comparison and the baselines are unchanged. The layer behaviour (client area narrower than requested under X11 without a window manager) remains a layer gap, not fixed here.
- **Results after the change** (`xplat/w7-pdfv`): Windows `PdfViewerLibrary.Test` -f net10.0-windows 598 passed, 1 skipped, 0 failed; Windows `PdfViewerLibrary.Gtk.Tests` 639 passed, 3 skipped, 0 failed; Linux `PdfViewerLibrary.Gtk.Tests` 641 passed, 3 skipped, 0 failed under xvfb twice and under Broadway once; MSBuild Release build of `PdfViewerLibrary` for net40, net45, net6.0-windows, net8.0-windows and net10.0-windows without errors.
- **Not covered:** macOS, a physical printer, a named printer on GTK (until the layer maps `PrinterName`), the Linux engine suite and the layer suites after this merge. (Superseded: see "Wave 7".)

## Wave 7: layer merge, layer repack and the named printer on GTK (2026-12-19)

- **Merges.** Gtk4.Windows.Forms: `xplat/w7-layer` into `gtk4` with `--no-ff` (`4557c336`): the printer name reaches GTK (`PrinterSettings.PrinterName` becomes the GtkPrintSettings "printer"), `ListBox` starts without a selection when the form is shown (it keeps the selected rows, not indices), `UseWaitCursor` shows the wait cursor, `TextBox.MaxLength` defaults to 32767, public `Application.UniqueApplication`, a sanitizer for the application id that never gives an invalid id, and the BOMs of wave 5 removed. PdfViewerLibrary: `xplat/w7-pdfv` (which carries `xplat/w6-zoomrect` and `xplat/w6-print`) into `xplat/integration` with `--no-ff` (`60dfab9`). The worktrees and branches were removed after `merge-base --is-ancestor`.
- **Layer repack.** All `Gtk.*` were packed again from `gtk4` `4557c336` at the same version 1.4.2464.26354 (Release, one project at a time: Drawing, Windows.Forms (Base), Resources.Extensions, FormsDesigner, Automation, Automation.Xunit, `-p:VersionSuffix=26354 -p:BuildProjectReferences=false`) into `C:\CommonLibrary\Packages` and copied into the feeds of Gtk4.Windows.Forms, `xplat/integration` and the main checkout; the cached 26354 folders were deleted on Windows and in WSL. Repacking at the same version is fine: `Net4x.NuGetUtility` evicts the cached package and these packages are not on nuget.org. `Gtk.Windows.Forms.dll` of the restored package contains the wave 7 members (`UniqueApplication`, `SanitizeApplicationId`).
- **Workaround removed.** `FormFieldEditor.Apply` reads the list box selection through `SelectedItems` again (the layer fix of wave 5, `387332e7`, now reaches the consumer). Covered by `FormFillingUiTests.AMultiSelectListBox_PicksSeveralValues` on GTK (33 of 33 `FormFillingUiTests` passed on Windows).
- **Named printer on GTK.** New `PrintToPdfPrinterTests.Print_ThroughGtkToMicrosoftPrintToPdfByName_WritesAPdfWithEveryPage` (GTK build only): `PlatformServices.Current.Print` with `PrinterName = "Microsoft Print to PDF"` and no file, so the layer runs a real print job on the driver. The driver's port (`PORTPROMPT:`) always shows its "Save Print Output As" dialog; the test finds it by class (`#32770`, button id 1, an Edit child, not the localized title), types the output path and clicks Save; a watchdog closes the dialog after 45 s so the test fails instead of hanging. It skips when the printer is missing, the session is not interactive, `CI`/`GITHUB_ACTIONS` is set, or the PDF printer is the default printer. It checks the file, `%PDF-`, the page count and the orientation of every page. Passed on Windows (unlocked session) 4 times. A fully silent print to that driver is not possible (layer EMULATION-GAPS 2.5).
- **Package.** `Net4x.PdfViewerLibrary.Gtk` 3.0.0.26353 packed again from `xplat/integration` (top-level, last; 0 errors, 19 warnings) and copied into `C:\CommonLibrary\Packages` (SHA256 `45ef1079c84c4f1c3f9730240872ed852cf58dbfd21a44b7bcf83ea0c64df03b`, 2239282 bytes); its cached folder was deleted. Nuspec: `Gtk.Drawing`, `Gtk.Resources.Extensions`, `Gtk.Windows.Forms.Base` `>= 1.4.2464.26354`, `license type="file"` `LICENSE.txt` (LGPL-3), `readme` `README.md` (byte-identical to `PdfViewerLibrary.Gtk/README.md`).
- **Visual check.** The user ran `PdfViewer.Gtk.Reference` on Windows and on Linux and reported that it looks good (done).

| Suite (after the wave 7 merges) | Windows | Linux (WSL Ubuntu, xvfb, `GDK_BACKEND=x11`, ICU, cairo) |
|---|---|---|
| `Gtk.Windows.Forms.Tests` (`gtk4` 4557c336) | not re-run after the merge (the track: 3120 passed, 22 skipped) | 3121 passed, 23 skipped, 0 failed |
| `Gtk.Drawing.Tests` | not re-run after the merge (the track: 1334 passed) | 1334 passed, 0 failed |
| `PdfViewerLibrary.Gtk.Tests` | blocked: the session was locked (`LogonUI.exe` running) from before the full run until the end of this wave; only the filtered runs above (35 of 35, unlocked) | 641 passed, 4 skipped, 0 failed, twice (with the pdf.js sources; the skips are the two printer tests and the two HDC tests) |
| `PdfViewerLibrary.Test` (`net10.0-windows`) | blocked: the session was locked (`LogonUI.exe` running); the first attempt also needed `StandardTypesWrappers.dll` copied back | n/a |
| `PdfViewerLibrary.Engine.Tests` (`net10.0`) | 4527 passed, 4 skipped, 0 failed | not re-run |

- **Not covered / open:** macOS; a physical printer; a named CUPS printer on Linux/macOS; a silent print to "Microsoft Print to PDF" through GTK (the driver always prompts); the ListBox focus gap for Tab, `Focus()` and `ActiveControl` entry (documented in the layer); one aborted test-host run of `PrintToPdfPrinterTests` together with `FormFillingUiTests` on Windows GTK that did not reproduce in three further runs of the same filter (cause unknown).
