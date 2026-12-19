# Net4x.PdfViewerLibrary.Gtk

The PdfViewerLibrary viewer controls, forms and utilities for `net10.0`, drawn with GTK 4 through the `Gtk.Windows.Forms`
WinForms emulation (`Gtk.Windows.Forms.Base` and `Gtk.Drawing`). The sources are the ones of `Net4x.PdfViewerLibrary`, with
the same namespaces and public types (`PdfViewerControl`, `PdfViewer`, `PdfViewerUtility`, `PdfToImageHelper`,
`PdfToTextUtility`, `IPdfWrapper`, ...). The PDF engine is the managed C# engine, so no native PDF code is needed. AcroForm
filling and saving (`IPdfFormDocument`) are included.

Use `Net4x.PdfViewerLibrary` for Windows-only WinForms applications and this package for applications that must also run
on Linux and macOS.

## Supported operating systems

| OS | Status |
|---|---|
| Windows 10/11 | Built and tested (unit tests and screenshots). |
| Linux | Built and tested on Ubuntu 24.04 under WSL2, with ICU and a headless Broadway display (`gtk4-broadwayd`, `GDK_BACKEND=broadway`): the test suite of this package passed twice there. Real desktops (WSLg, X11, Wayland) and `xvfb` were not covered by the latest run; the sample was only checked to start. Other distributions with GTK 4 should work but were not tested. |
| macOS | Not tested. GTK on macOS must run on the process main thread and there is no test host for it yet: treat it as build-only. |

## Requirements

- .NET 10 (`net10.0` only).
- The GTK 4 runtime. The library does not ship it:
  - Windows: the GtkSharp4 runtime. The `Gtk.Windows.Forms.Base` build targets download a GTK 4 bundle (under
    `%LOCALAPPDATA%\Gtk`) when the application is built.
  - Linux: `libgtk-4-1` (Debian and Ubuntu; `gtk4` on Fedora and Arch). It brings in cairo, pango, gdk-pixbuf and glib. A
    display is needed (X11 or Wayland); headless hosts can use `xvfb-run` with `GDK_BACKEND=x11`.
  - macOS: `brew install gtk4`.
- ICU (`libicu` on Linux). **Do not enable invariant globalization**: password handling normalizes passwords with Unicode
  NFKC and fails without ICU. On a host without ICU the localized satellite assemblies (`it`, `es`, ...) are also dropped
  from the build of your application unless `DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=false` is set at build time.
- Build-time side effect of `Gtk.Windows.Forms.Base`: its targets can rewrite the consuming project (a `net10.0-windows`
  project is converted to `net10.0`) and process the `.resx` files in the project folder. Set `SkipGtkConvert` to opt out.
- On Windows, make `Main` `[STAThread]`. When the library is first used from another kind of thread (for example a console
  application that only exports pages), it initializes GTK once on a dedicated STA thread.

## Differences from the Windows package

- **Window handles and device contexts.** `DrawPageHdc`, `FitToWidth(IntPtr)` and `FitToHeight(IntPtr)` of `IPdfWrapper`
  throw `PlatformNotSupportedException`, as do `Graphics.GetHdc`/`FromHdc`/`FromHwnd` of the layer. The `RenderPage(IntPtr, ...)`
  overloads do not throw: the handle is ignored and the page is rendered as `RenderPage(bool, bool)` does. Use
  `IPdfPortableRendering` (`DrawPage(Graphics)`, `FitToWidth(Size)`, `FitToHeight(Size)`, `RenderPage(bool, bool)`), which
  `Wrapping/Managed/PdfWrapper` implements and which works in the Windows package too.
- **Hooks.** `PdfViewerControl.Hinstance` and `PdfViewerControl.EntryAssembly` keep the value you set and ignore it: there
  are no global mouse hooks. Link hover and link clicks use the mouse events of the page view.
- **`IsActive`.** The control reacts to the mouse while its form is the active one or the control has focus. On Windows the
  corresponding check never succeeds and the viewer works through the control events only.
- **Rubber band.** The zoom rectangle mode cannot be entered in the product, on this package or on the Windows one: nothing
  assigns the cursor status `Zoom` (the field is read-only and fixed to `Move`). The frame is drawn as an overlay of the page
  view paint, not as an XOR line, but it is reached only by tests that set the status by reflection. This is pre-existing dead
  code, pending a decision on whether to remove it or to give it an entry point.
- **Printing.** Printing goes through `PrintDocument`: each page is the engine's bitmap drawn at the printer resolution
  (clamped to 150-300 dpi, 300 by default) and fitted into the page margins. The layer keeps every page of a job in memory
  until it is printed, so the resolution of a long job is lowered (never below 100 dpi) to stay within about 512 MB; a job of
  more than about 600 pages still exceeds that. *Print to file* writes PostScript, as on Windows. Printing to a physical
  printer was not tested.
- **Links.** URI links open with the default handler of the platform (`xdg-open`, `open`, the shell on Windows), in this
  package and in the Windows one.
- **Text and exports.** `PdfToTextUtility` extracts the text without creating a form. A PDF that needs a password throws
  `SecurityException` instead of showing the password dialog. JPEG, PNG and HTML images are encoded by the managed encoders
  of the engine, so the bytes are the same on every OS.
- **Bitmaps.** Members that return a `Bitmap` return the `Gtk.Drawing` type, not the one of `System.Drawing.Common`.
- **Look.** Toolbars, dialogs and fonts of the chrome are the ones of the platform, so they differ per OS. The rendered
  pages are identical; PDF fonts that are not embedded are substituted from the system fonts that are installed.

## Release prerequisite

The package depends on packages that exist only in the local feed until they are published. Publish them together, before
`Net4x.PdfViewerLibrary.Gtk`:

- `Gtk.Drawing`, `Gtk.Windows.Forms.Base` and `Gtk.Resources.Extensions` at the build that this package requires
  (`[1.4.2464.26354,)`), and `Gtk.Windows.Forms.Automation.Xunit` at the same build for the tests.
- `Net4x.InputBoxLibrary.BaseTypes` and `Net4x.InputBoxLibrary.Common` (2.0.0.26352) and `Net4x.WindowsFormsLibrary.Gtk`
  (2.0.0.26352). The package itself requires `Net4x.InputBoxLibrary.Gtk` 2.0.0.26350, which is on nuget.org.

The Gtk packages are versioned by date, so two different builds of the layer can carry the same number. Publish the set that
was built from one layer commit, and do not restore an earlier build under the same number.

## License

The package is licensed under the GNU Lesser General Public License v3.0 (LGPL-3.0), the licence of the Gtk4.Windows.Forms layer it is built on. See `LICENSE.txt` in the package.
