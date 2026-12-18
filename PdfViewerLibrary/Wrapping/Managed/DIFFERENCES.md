# Managed adapter versus the native wrapper

Audit of `Wrapping/Managed` against `Wrapping/x86|x64` (native engine observed as a black box through the
public interfaces). Behaviour that callers can observe is the same, except for the points below.

## Matched to the native engine (with dual-engine tests)

- `FindFirst`/`FindNext`/`FindPrevious`: `SearchResults` holds only the current hit; the direction flag is ignored
  (native does); `PdfSearchFromBegin` starts at page 1, `PdfSearchFromCurrent` at the current page; there is no
  wrapping: moving past either end returns 0 and empties `SearchResults`; `CurrentPage` is **not** changed (the
  viewer sets it from `SearchResults[0]`). `FindNext` after `FindText`, or with another text, behaves as `FindFirst`
  from the current page.
- `FindText` with a backward search lists the hits from the last one.
- `PageWidth`/`PageHeight` truncate the pixel size (`(int)`), they do not round.  The rendered bitmap (and what `DrawPageHdc` paints) is the truncated size too, whereas native paints the rounded
  size (up to one extra pixel column and row; for a rotated page `PageWidth`/`PageHeight` are not swapped in either engine).
- `ExportJpg`: `%d` / `%0Nd` in the file name is replaced by the page number (the export dialog uses
  `name-page%d.jpg`); without it every page goes to the same file (the last wins); the return value of the
  `ExportJpgProgress` handler is ignored (only `CancelJpgExport` stops); an empty page range returns 0 and only raises
  `ExportJpgFinished`. Page numbers outside the document are clamped (native crashes there).
- `ExportText`: an unwritable target returns 2 (native); `rawOrder` is answered with the physical layout text.
- `RenderFinished` is raised when the wrapper is no longer busy (`IsBusy == false` inside the handler), as native.
- `DrawPageHdc(IntPtr.Zero)` returns true once a page was rendered.
- `LoadThumbnail` returns the cached bitmap itself (same instance on repeat calls, as native). The page owns it until
  dispose or reload: callers must not dispose it.

## Threads

| Event | Managed thread |
| --- | --- |
| `RenderFinished`, `RenderNotifyFinished` (threaded render) | thread-pool thread |
| `RenderNotifyFinished` (synchronous `RenderPage`) | the caller |
| `RenderThumbnailFinished` | thread-pool thread; never raised after dispose/reload |
| `ExportJpgProgress`, `ExportJpgFinished` | thread-pool thread |
| `PdfLoadBegin`, `PdfLoadCompeted` | the caller |

The controls marshal all of them with `Invoke`/`BeginInvoke`. No event is raised while an internal lock is held, so a
handler that waits for the UI thread cannot deadlock with `Dispose`/`LoadPdf`.

## Cancellation, re-entrancy, disposal

- Every use of the engine document takes one lock (`ManagedPages.SyncRoot`); `Close` (dispose or reload) sets
  `Closed`, waits for the render that is inside the engine and drops all state. Work that starts afterwards throws
  `ObjectDisposedException` internally and is reported as a failed render/thumbnail.
- Threaded render requests made while one waits to start are merged into it (one render of the latest page and zoom).
- Disposing releases the rendered bitmap and the page thumbnails; `Pages` of a closed wrapper is empty.

## Intentional differences (not fixed)

- `Pages[n]` returns the same `IPdfPage` object every time (native creates a new one per access); thumbnail events
  therefore reach every subscriber.
- `Zoom`/`RenderDpi` take effect in `PageWidth`/`PageHeight` at once; native reports the size of the last render
  until the next one.
- `ExportJpgFinished` is raised after `IsJpgBusy` went false (native raises it while still busy).
- `RenderNotifyFinished` is raised after every render (native never raised it in our probes); the control only
  uses it to refresh the text tab.
- An empty search text finds nothing (native finds the first word).
- `CurrentPage` out of range is clamped (native crashes with an access violation).
- `rawOrder` text export does not reproduce the native raw order (no spaces between separately shown strings).
- Not supported, owned by other tasks: `PrintToFile`, `ExportHtml`, `GetImage`, `PerfomLinkAction`.
