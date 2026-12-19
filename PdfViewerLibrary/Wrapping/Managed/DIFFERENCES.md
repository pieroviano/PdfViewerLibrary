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

## Forms (AcroForm)

The native engine had no form support, so there is nothing to match there: the form API (`IPdfFormDocument`) exists only
in the managed engine, and annotation appearances (also of non-widget annotations) are drawn only by it. The behaviour is
that of pdf.js (commit `79cabe36`, ported and checked against recorded pdf.js output), except for the points below.

### Limits (by design)

- No JavaScript: calculation, format, validation and keystroke scripts do not run; the JavaScript triggers of `/AA` (K, F, V, C and the other JavaScript actions) and `/CO` are
  ignored; a ResetForm/SubmitForm action in a widget's `/A` or `/AA` `/D`, `/U` is carried out (pdf.js runs them in its scripting sandbox). Values are stored as given.
- No XFA: only the AcroForm is used. For an XFA-only document `HasXfa` is `true` and there are no fields; in a hybrid
  document the values are the AcroForm's (an XFA datasets value is read only where pdf.js uses it to display a field).
- No signing and no signature verification; signature fields are listed and drawn. Any save appends to the file, so
  readers report existing signatures as "modified after signing".
- No form creation, no rich text values (`/RV`, the plain value is used), no editing of other annotations.
- `Required` is reported, not enforced. A `/P` that forbids filling in forms makes the fields read-only for the API
  (`IsReadOnly`) but does not stop `Save` (as pdf.js, which does not block either); `Reset` also resets fields with the ReadOnly flag (as PDF 32000-1 12.7.5.3 and pdf.js), but does nothing when `/P` forbids filling in forms.
- `SubmitForm` only raises `SubmitRequested`; the `/Next` chain, other action types, ImportData, `/CharSet` and the
  coordinate and format details of submitting are not handled. Push button destinations and URLs are not followed.
- `GetWidgets(page)` is in `/Annots` order. The viewer applies the page's `/Tabs` (R, C) order for the Tab key; `S` keeps
  the `/Annots` order.

### Deviations from pdf.js

- **Last radio button switched off:** pdf.js leaves the group's `/V` as it was; the engine writes `/V /Off`.
- **Text the field font cannot encode:** it is drawn through a generated Type 0 font (`FakeUnicodeFont`). pdf.js measures
  the glyph widths with a canvas; the engine has none and uses the Helvetica metrics (Courier, 600, for the monospace
  family of comb fields; 1000 for CJK, kana, Hangul and full width forms, 556 for any other code point outside the Latin
  metrics), so the spacing of such text is approximate. For saving, as in pdf.js, no appearance is written and
  `/NeedAppearances true` is set.
- **Inline `/AcroForm`:** pdf.js updates the AcroForm (`/NeedAppearances`) only when it is an indirect object; when it is
  inlined in the catalog the engine writes a new catalog object.
- **Flatten:**
  - widgets that are hidden or `NoView`, and widgets without an appearance, are removed without drawing (pdf.js keeps the
    latter);
  - visibility follows the display intent (`Hidden`, `NoView`); the `Print` flag is not consulted, so a visible widget
    without `Print` is still flattened;
  - kept with their field: signature fields (unless `IncludeSignatures`), barcode (`/PMD`) widgets, widgets whose text
    the font cannot encode, widgets that no page lists, and pages whose content has a restore (`Q`) without a save;
  - links, markup annotations and popups stay; the structure tree is not updated.
- **Widget actions:** a widget's own `/A` wins; else `/AA` mouse down (`/D`), then mouse up (`/U`), the order of pdf.js
  (viewers that act on mouse up would run `/U` first when both exist). The `/Dest` dictionary is also honoured.
- **`/V null`:** an explicit null and a missing key cannot be told apart in the engine dictionaries, so a `/V null` does not
  stop the lookup in the parent fields the way it does in pdf.js.
- **Empty choice value:** gives an empty appearance (pdf.js asserts).
- **Reference data:** the appearance generation and the saved files are compared with pdf.js output recorded in
  `PdfEngine/corpus/pdfjs-oracle`; pdf.js runs in Node without a canvas there, so `FakeUnicodeFont` text, image decoders
  that need wasm and flattening have no pdf.js reference.

### Saving

- An incremental update only; an encrypted document stays encrypted (RC4, AES-128, AES-256) with its own key and the user
  password is enough. The xref is of the same kind as the last one (table or stream). A document opened through
  reconstruction (broken xref) is saved with a self-contained xref section that lists every object.
- Saving over the loaded file goes through a temporary file in the same folder. If reloading the saved bytes fails the
  exception is thrown although the target was written.
- After a save the wrapper reloads the document: `IPdfFormField` and `IPdfFormWidget` objects stay valid, the current page
  is kept, `IsModified` is `false`; the thumbnails and render caches of the changed pages are dropped.
