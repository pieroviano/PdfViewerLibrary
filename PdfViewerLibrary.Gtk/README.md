# Net4x.PdfViewerLibrary.Gtk

The PdfViewerLibrary viewer controls, forms and utilities for `net10.0` on Windows, Linux and macOS, over the
`Gtk.Windows.Forms` WinForms emulation (GTK 4). The sources are the ones of `Net4x.PdfViewerLibrary`; the PDF engine is the
managed C# engine, so no native PDF code is needed.

## Requirements

- .NET 10.
- The GTK 4 runtime: Linux `libgtk-4` (distribution packages), macOS `brew install gtk4`, Windows the GtkSharp4 runtime.
- ICU (`libicu` on Linux). Do not enable invariant globalization: password handling needs Unicode normalization.

## Differences from the Windows package

- The `IntPtr` members of `IPdfWrapper` (`DrawPageHdc`, `FitToWidth(IntPtr)`, `FitToHeight(IntPtr)`, `RenderPage(IntPtr, ...)`)
  throw `PlatformNotSupportedException`; use `IPdfPortableRendering`.
- `PdfViewerControl.Hinstance` and `EntryAssembly` are ignored (there are no global mouse hooks).
- Printing goes through `PrintDocument`; printing to a file writes PostScript.
- Links open with the shell handler of the platform.
