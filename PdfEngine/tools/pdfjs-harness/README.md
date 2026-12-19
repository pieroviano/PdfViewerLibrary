# pdf.js reference harness

Runs the pinned pdf.js sources (submodule `PdfEngine/external/pdf.js`, read-only) in Node, so the AcroForm work can
compare our form model, appearance streams and saved files with pdf.js.

pdf.js commit: `79cabe3657648676ceaeb76d3677fd1abff73e77` (Apache-2.0). The harness does not modify the submodule and has
no npm dependencies.

## Setup

1. A Node with `module.registerHooks`, `Promise.try` and `Uint8Array.prototype.toHex` (Node 22 and 24 lack the last ones; developed with Node 26.13.1).
2. The pdf.js checkout: `PdfEngine/external/pdf.js` (`git submodule update --init`), or point `PDFENGINE_PDFJS_DIR`
   at any checkout of that commit (only `src/` and, for the corpus, `test/pdfs/` are read).
3. Nothing to install. No `npm install`, no build: the scripts import `src/pdf.js` and `src/core/worker.js` directly.

```
set PDFENGINE_PDFJS_DIR=C:\path\to\pdf.js        (optional)
node fields.mjs <pdf> [password]
node check.mjs  <pdf> [password]
node save.mjs   <pdf> <values.json> <out.pdf> [password]
node genvalues.mjs <pdf> [password] > values.json
node generate-oracle.mjs [fields|save|all]
```

Every script prints its result as JSON on stdout. pdf.js warnings go to stderr. `fields.mjs` and `check.mjs` print
`{"error": ...}` / `"ok": false` and exit with 1 when the file cannot be read.

## Scripts

- `fields.mjs`: `{ numPages, fieldObjects, widgets }`. `fieldObjects` is `PDFDocumentProxy.getFieldObjects()`
  (the core `PDFDocument.fieldObjects.allFields`: full field name to array of `getFieldObject()` results; a Map in
  pdf.js, an object here). `widgets` is the data of every Widget annotation from `PDFPageProxy.getAnnotations({intent:"any"})`
  (core `Page.getAnnotationsData`): annotationType, fieldName, fieldType, fieldValue, rect, hidden, readOnly,
  checkBox/radioButton/pushButton, exportValue, buttonValue, options, combo, multiSelect, comb, multiLine, maxLen,
  textAlignment, defaultAppearance (the parsed /DA: fontName, fontSize, fontColor), fieldFlags (use `& 0x40000` for the
  editable combo flag), id, page and more. Choice field values are arrays of export values.
- `check.mjs`: opens the file (verbosity 1, `stopAtErrors`), walks every page's operator list for the `display` and `print` intents with
  `AnnotationMode.ENABLE` (not `ENABLE_FORMS`: that mode skips the appearance streams of widgets that have an HTML
  counterpart, so text and choice appearances would never be evaluated), after a raw-byte pass that checks every
  stream's `/Length` ends at `endstream` (pdf.js silently falls back to scanning when it is wrong). It prints `{ ok, numPages, pages[].operators, fields: { name: { type, value, widgets } },
  fieldObjectNames, warnings, errors }`. This is the independent reader check for files we save. pdf.js is lenient (it
  silently rebuilds a broken xref and skips bad content), so every `Warning:` line it logs is collected in `warnings`
  and makes `ok` false, except known environmental ones (no canvas/DOMMatrix/Path2D, wasm loader, unembedded fonts,
  no ICC support, no OffscreenCanvas for widget appearances, push buttons without actions). Image decoders whose wasm module is not wired (JBig2, OpenJPEG: "... failed to initialize") are reported in `environmental`, not as errors or warnings. Stream `/Length` values are checked against the definition of an indirect `/Length` object in effect in the stream's own revision (before the next `%%EOF`). `ok` does not prove the last revision was read: if the final
  incremental section (xref, trailer or startxref) is dropped, pdf.js reads the previous revision without a warning.
  Callers must compare `fields[*].value` with the values written; `lastStartXRef` is the last `startxref` offset in the file.
- `save.mjs`: sets values through `doc.annotationStorage.setValue(annotationId, { value })` exactly as the viewer does, then
  calls `PDFDocumentProxy.saveDocument()` (the worker's `SaveDocument` handler: `Page.save`, then `incrementalUpdate`
  in `writer.js`) and writes `<out.pdf>` plus `<out.pdf>.appearances.json`.
- `genvalues.mjs`: writes a values.json that changes every writable text, choice, check box and radio field.
- `generate-oracle.mjs`: regenerates `PdfEngine/corpus/pdfjs-oracle`.

### values.json

Keys are full field names (applied to every widget of the field) or `"id:<annotation id>"` (for example `"id:12R"`).

| field | value | what is stored in annotationStorage |
| --- | --- | --- |
| text | string | `{ value: string }` per widget |
| combo / list | export value string, or array of export values (multi select) | `{ value }` |
| check box | `true` / `false` (every widget); for check boxes whose widgets have distinct export values, a string selects only the widget with that `exportValue` | `{ value: boolean }` per widget |
| radio group | the button value to select | `{ value: widget.buttonValue === chosen }` per widget |

Strings are Unicode; pdf.js turns them into a PDF string with `stringToAsciiOrUTF16BE` (Latin-1 text with non-ASCII
characters is written as UTF-16BE) and draws appearances through the standard fonts.

### appearances.json

```
{ "source": "<pdf>", "widgets": [ { id, fieldName, fieldType, value, changed, as, apRef, streams } ] }
```

`streams` maps appearance state (`""` for a single stream, else the /N sub-dictionary key such as `Off`) to the decoded
stream content of the saved file, read back with the pdf.js core (`LocalPdfManager`, decrypting). Strings are one byte per
character (Latin-1) as in pdf.js, JSON-encoded. `changed` compares against the original file (AP reference, /AS, stream
text). A widget pdf.js decides not to touch (unchanged value, or no appearance it can build, for example the
`crypt_filters` case) has `changed: false`.

## Oracle data (`PdfEngine/corpus/pdfjs-oracle`)

- `fixtures/`: `FormFixtures.BuildFull` in 10 variants (xref table / xref stream x none, RC4-40, RC4-128, AES-128, AES-256)
  plus `fixtures.json` (file names and passwords). The AES fixtures are not byte-reproducible (random IV): the committed
  fixtures are authoritative, and the fields/save oracles must be regenerated whenever they are re-exported. Written by the test `PdfJsHarnessTests.ExportFormFixtures`:
  ```
  set PDFENGINE_EXPORT_FORM_FIXTURES=<repo>\PdfEngine\corpus\pdfjs-oracle\fixtures
  dotnet test PdfEngine/PdfEngine.sln -c Release --filter FullyQualifiedName~ExportFormFixtures
  ```
- `fields/<pdf file name>.json`: `fields.mjs` output for every file of `corpus/forms.json` (with its password) and every
  fixture. The two unreadable corpus files (`poppler-*-fuzzed.pdf`) record `{ "error": ... }`.
- `save/<case>/`: `values.json` (from `genvalues.mjs`), `out.pdf` and `out.pdf.appearances.json` for the 10 fixtures and 12
  corpus forms (see `SAVE_CORPUS` in `generate-oracle.mjs`). Values: Latin-1 accented text, a long multi-paragraph text
  for multiline wrapping, 8+ characters for comb fields, `"Not in the list \u00e9"` for editable combos, a different
  option for combos/lists, toggled check boxes, another radio button.
- Regenerate: `node generate-oracle.mjs all` (about 35 s). The saved PDFs differ between runs only in the `/M`
  modification date and the file ID that pdf.js generates; compare appearance streams and field values, not file bytes.

## C# side

`tests/PdfViewerLibrary.Engine.Tests/Forms/PdfJsHarness.cs`: `PdfJsHarness.Run("check.mjs", args)` returns exit code,
stdout and stderr (`HarnessResult.Json` parses stdout). `[PdfJsHarnessFact]` / `[PdfJsHarnessTheory]` skip with a message when node
(PATH or `PDFENGINE_NODE`, with the features above) or the pdf.js sources are missing. Smoke tests are in `PdfJsHarnessTests.cs`.

## Shims needed to run pdf.js `src` in Node (all in `lib/setup.mjs`)

- Bare import aliases (`display-node_utils`, `display-binary_data_factory`, `display-network_stream`, `pdfjs-lib`) that the
  gulp build rewrites are resolved with `module.registerHooks`.
- `globalThis.PDFJSDev`: `src/display/api.js` reads `PDFJSDev.test("LIB")` in its Node branch, which crashes unbuilt. A
  macro object emulating the generic testing library build (`GENERIC`, `TESTING`, `LIB` true; `MOZCENTRAL`,
  `WORKER_THREAD`... false) is installed.
- `globalThis.pdfjsWorker = { WorkerMessageHandler }` makes pdf.js run its worker code in-thread (fake worker), as in its own
  Node unit tests, instead of looking for `pdf.worker.mjs`.
- `Math.sumPrecise` does not exist in Node 26 (V8): pdf.js calls it when writing appearances. An exact Shewchuk summation
  polyfill is installed when it is missing.
- No `@napi-rs/canvas` and no `OffscreenCanvas`: `isOffscreenCanvasSupported` is false, so fonts that need canvas
  measurement are not created (no `FakeUnicodeFont`), and images are decoded by pdf.js's own decoders, never by canvas.
  pdf.js prints "Cannot load @napi-rs/canvas" / "Cannot polyfill DOMMatrix, Path2D" warnings; they are harmless because
  nothing is rendered. `console.log` is redirected to stderr so stdout carries only the JSON.
- Standard font data and CMaps: `standardFontDataUrl` and `wasmUrl` are both `<pdf.js>/external/hellbox/` (the `*.hbgd`
  fonts, `unicode.bin` and `hellbox_bg.wasm`), as in pdf.js's `test/unit/test_utils.js`; `cMapUrl` is
  `<pdf.js>/external/bcmaps/` (packed). The Node factory reads them with `fs.readFile`, so they are plain paths with a
  trailing `/`, not `file:` URLs. Hellbox is the only wasm in that folder: openjpeg, jbig2 and qcms live in their own
  `external/<name>/` folders and are not wired up (pdf.js then logs "No ICC color space support" for ICC profiles and
  falls back). `useSystemFonts` is false and `disableFontFace` true so results do not depend on the machine's fonts.
- Not run: scripting (`enableScripting`, `pdf.sandbox`), XFA (`enableXfa` is off, so XFA forms are read through their
  AcroForm part), flatten, editor annotations, struct tree updates.
