# Plan: AcroForm filling in PdfViewerLibrary

## Goal

Let users read, fill and save interactive PDF forms (AcroForms), both from code and directly in the viewer.

Work happens in the worktree `C:\CommonLibrary\_Worktrees\acroforms`, branch `feature/acroforms`, started from
`develop` at `8b404d7`.

## Scope

Decided with the user on 2026-12-18.

**In scope:**

- **Filling:** a public API to read and set field values and to save, plus in-place filling in `PdfViewerControl`.
- **Field types:** text, check box, radio button, combo box and list box. Each can be read and set, and its appearance
  is regenerated when the value changes.
- **Saving:** an incremental update. An encrypted document stays encrypted with its own key.
- **Flatten on save:** an option that burns the field appearances into the page content and removes the form.
- **Signature fields, view only:** list them and show their appearance. There is no signing and no verification.
- **Actions:** the `ResetForm` action is carried out. A `SubmitForm` action only raises an event; the library makes no
  HTTP request.

**Out of scope:**

- JavaScript: no calculation, formatting, validation or keystroke scripts. `/AA` and `/CO` are ignored. Values are set
  exactly as given.
- XFA forms. When a document has both XFA and an AcroForm, the AcroForm is used.
- Creating new fields, signing, and verifying signatures.
- Rich text values (`/RV`).
- Non-widget annotation editing (comments, ink, ...).

## Starting point (verified in the code, 2026-12-18)

- **The engine has no form support.** `Document/Page.cs` reads only link annotations (`GetLinks`, ported from pdf.js
  `annotation.js` `LinkAnnotation`). Nothing parses `/AcroForm` or widget annotations.
- **Annotation appearances are never drawn.** `Ops.BeginAnnotation` and `Ops.EndAnnotation` are handled by
  `CanvasGraphics`, but no code emits them. `PageEvaluation.GetOperatorList` evaluates only the page content stream.
  So today every annotation is invisible, filled-in form values included.
- **The engine cannot write PDFs.** There is no serializer, no xref writer and no save path.
- **The crypto side is half there.** `Core/Crypto.cs` already declares `Encrypt(byte[] data, byte[] iv)` on its ciphers.
  Whether every cipher (RC4, AES-128, AES-256) really encrypts must be checked in Phase 4.
- **The library has no form API.**
  - `IPdfWrapper` has nothing for forms.
  - `Utility/PdfWrapperCreator` always returns `Wrapping.Managed.PdfWrapper`, backed by `ManagedDocument` and
    `ManagedPages`.
  - Neither the viewer nor the `PdfViewer` form has a Save command.
- **The viewer listens to global mouse hooks.** `PdfViewerControl` uses `HookManager.MouseDown/Up/Move`. The parallel
  branch `gtk-windows-forms` (`PdfViewerLibrary-CrossPlatform-Plan.md`, decision 6) replaces them with control-level
  events. The form UI must not add new Win32 dependencies.
- **The corpus has plenty of forms.** In `PdfEngine/external/pdf.js/test/pdfs`:
  - 173 PDFs contain `/AcroForm`.
  - 6 have signature fields.
  - 10 of the form PDFs are encrypted.
  - 4 contain XFA.

  Among them are `annotation-text-widget.pdf`, `annotation-button-widget.pdf`, `annotation-choice-widget.pdf`,
  `annotation-tx*.pdf`, `annotation_hidden_noview.pdf` and `acroform_calculation_order.pdf`.

## Sources

- **What to port from:** pdf.js at the pinned submodule commit `79cabe36` (Apache-2.0), the same source as the rest of
  the engine. The relevant files are:
  - `src/core/annotation.js`: `AnnotationFactory`, `Annotation.getOperatorList`, `WidgetAnnotation`,
    `TextWidgetAnnotation`, `ButtonWidgetAnnotation`, `ChoiceWidgetAnnotation`, `SignatureWidgetAnnotation`,
    `_getAppearance`, `save`;
  - `src/core/default_appearance.js`: parsing and creating `/DA`;
  - `src/core/writer.js`: `writeObject` and `incrementalUpdate`;
  - `src/core/document.js`: `fieldObjects`;
  - `test/unit/annotation_spec.js` and `writer_spec.js`, whose expected values we port as test oracles.
- **Every ported file says so in its header:** pdf.js file, commit and license, as existing engine files already do.
- **pdf.js is not a model for the viewer UI**, which is rendered in HTML there. The UI is written from scratch on
  WinForms.

## Decisions

| # | Question | Decision | Why |
|---|---|---|---|
| 1 | Where the form logic lives | A new namespace `PdfViewerLibrary.Engine.Forms` in the engine: field model, appearance generation, reset. A new namespace `PdfViewerLibrary.Engine.Writing`: serializer, incremental update, flatten. | The engine stays UI-free and can be tested headless. This also matches the cross-platform plan, where the engine gets a `net10.0` TFM without `System.Drawing`. |
| 2 | Annotation drawing | Draw the `/AP /N` appearance of **every** annotation type, not just widgets. Follow pdf.js `Annotation.getOperatorList`: the `BBox`/`Matrix` → `Rect` transform, `/AS` state selection, the Hidden/NoView/Print flags, display vs print intent, and optional content on the annotation. Appearances are generated only for widgets. | It is the same code path, and drawing all annotations fixes a fidelity gap that exists today. Its effect on the corpus is measured, not assumed (Phase 1 exit). |
| 3 | When appearances are regenerated | For any field whose value was changed through the API. Also when the AcroForm has `/NeedAppearances true` (for drawing only; the file is not rewritten unless saved). Unchanged fields keep their stored appearances. | This keeps documents that are opened but never edited byte-identical, and it matches pdf.js. |
| 4 | Save format | **Incremental update only**: the original bytes, followed by the changed objects, a new xref section of the **same kind as the last one** (a table, or a stream for xref-stream files), and a trailer with `/Prev`. Flatten is incremental too: it rewrites the page objects and removes the widget annotations and the fields. | It is safe and fast, it never re-serializes objects we did not touch, and it keeps existing signatures byte-valid. (Readers will report "modified after signing", which is correct.) |
| 5 | Encryption | Encrypt new strings and streams with the document key and per-object key, for RC4 and AES-128/256, using the original `/Encrypt` dictionary. The user password is enough to save. If the owner restricted form filling (`/P` bit 9 and bit 6 clear), saving still works and `IPdfFormField.IsReadOnly` reports the restriction. | Saving must not silently decrypt a document. Honouring permissions follows pdf.js's behaviour of not blocking. |
| 6 | Saving over the open file | `Save(path)` writes to a temporary file in the same folder, then replaces the target. This is allowed for the currently loaded file because the engine keeps the document in memory; Phase 4 verifies that. After saving, the wrapper reloads from the new bytes. | Avoids a half-written file and stale xref offsets. |
| 7 | Library API | New interfaces in `PdfViewerLibrary/Interfaces`: `IPdfForm`, `IPdfFormField`, `IPdfFormWidget`, plus `PdfFormFieldKind`, `PdfFormFieldFlags` and `PdfFormSaveOptions` in `Model`. They are exposed through a **new interface `IPdfFormDocument`** (`IPdfForm Form { get; }`) implemented by `Managed.PdfWrapper`, and through a `PdfViewerControl.Form` property. **`IPdfWrapper` is not changed.** | Keeps the public `IPdfWrapper` binary compatible, the same rule as decision 4 of the cross-platform plan. No `IReadOnly*`, `ValueTuple`, `Span` or `async`: the library still targets net40. |
| 8 | Field values | `string Value` for text, choice and buttons (the export value of the checked state, or `Off`). `IList<string> Values` for multi-select list boxes. `bool Checked` as a convenience for check boxes. Each widget exposes its export value. | This maps directly to `/V` without inventing a richer type system, and stays readable from code. |
| 9 | Viewer editing | **One floating editor at a time**: a WinForms `TextBox` (single line, multi-line, password, `MaxLength`), `ComboBox` or `ListBox`, placed over the active widget at the current zoom and rotation. Clicking a check box or radio button toggles it directly, without an editor. All other fields are drawn by the engine. | Uses only standard controls, which Gtk4.Windows.Forms emulates, and adds no HDC and no hooks. One editor avoids hundreds of child controls on large forms. |
| 10 | Input on the page | Hit-testing and the editor use **control-level mouse and keyboard events on `PageViewer`**, not `HookManager`. | Works on both the Windows build and the planned GTK build, and does not conflict with the hook removal on `gtk-windows-forms`. |
| 11 | Submit | `SubmitForm` raises `IPdfForm.SubmitRequested` with the URL, flags and the selected field values (name → value). It sends nothing. | The host application decides about networking. Out of scope otherwise. |

## Public API sketch (Phase 5 finalises it)

```csharp
public interface IPdfFormDocument { IPdfForm Form { get; } }      // implemented by Managed.PdfWrapper

public interface IPdfForm
{
    bool HasForm { get; }
    bool IsModified { get; }
    bool HasXfa { get; }                       // XFA present: only the AcroForm is used
    IList<IPdfFormField> Fields { get; }       // terminal fields, document order
    IPdfFormField GetField(string fullName);   // null when missing
    IList<IPdfFormWidget> GetWidgets(int page); // tab order of the page
    void Reset();                              // to /DV, like a ResetForm action without /Fields
    void Reset(IEnumerable<string> fullNames, bool exclude);
    void Save(string fileName, PdfFormSaveOptions options);
    void Save(Stream stream, PdfFormSaveOptions options);
    event EventHandler<PdfFormFieldChangedArgs> FieldChanged;
    event EventHandler<PdfFormSubmitArgs> SubmitRequested;
}

public interface IPdfFormField
{
    string FullName { get; }  string PartialName { get; }  string AlternateName { get; } // /TU
    PdfFormFieldKind Kind { get; }             // Text, CheckBox, RadioGroup, PushButton, ComboBox, ListBox, Signature
    PdfFormFieldFlags Flags { get; }           // ReadOnly, Required, NoExport, Multiline, Password, Comb, Edit, MultiSelect, ...
    bool IsReadOnly { get; }                   // flag or document permission
    string Value { get; set; }  IList<string> Values { get; }  bool Checked { get; set; }
    string DefaultValue { get; }
    int MaxLength { get; }                     // 0 = none
    IList<PdfFormOption> Options { get; }      // export value + display text, for choice fields
    IList<IPdfFormWidget> Widgets { get; }
    bool IsSigned { get; }                     // signature fields: /V present
}

public interface IPdfFormWidget
{
    IPdfFormField Field { get; }
    int Page { get; }                          // 1-based, like the rest of the library
    RectangleF Rectangle { get; }              // PDF user space of the page
    string ExportValue { get; }                // check boxes and radio buttons
    bool IsHidden { get; }                     // Hidden/NoView
}
```

Setting a value checks the field type, the options for non-editable choice fields, and `MaxLength`. On violation it
throws `ArgumentException`. Setting a read-only field throws `InvalidOperationException`.

## Phases

Each phase has exit criteria. The plan is finished only when every phase meets them.

### 0. Fixtures and oracles (scouting, no product code)

- Extend `PdfViewerLibrary.Test/TestPdfBuilder.cs`, and add an engine-side equivalent, with synthetic form PDFs:
  - every field type;
  - inherited `/FT`, `/Ff`, `/DA` and `/V` through parent fields;
  - radio groups with kids, and radios that turn on in unison;
  - comb and `MaxLen` fields;
  - `/NeedAppearances` set;
  - fields without `/AP`;
  - widgets merged into their field dictionary;
  - variants with an xref table and with an xref stream;
  - variants encrypted with RC4, AES-128 and AES-256.
- Choose the corpus subset from the 173 form PDFs and record it in `PdfEngine/corpus/forms.json`: file, field count,
  types, encryption, xref kind. All 6 signature PDFs and all 10 encrypted form PDFs are included.
- Port the expected values of pdf.js `test/unit/annotation_spec.js` (widget appearance strings, field data) and
  `writer_spec.js` (serialized objects, xref sections) as test data.

**Exit:** the fixtures build, the corpus subset is recorded, and the oracle data is checked in with its source noted.

### 1. Annotation appearance drawing (engine)

- Add an annotation model under `Document/` or `Forms/` (decide in Phase 0): subtype, `Rect`, `F` flags, `AP`/`AS`,
  `BS`/`Border`, `MK`, `OC`. This is the `AnnotationFactory` subset.
- Add `PageEvaluation.GetOperatorList(intent, includeAnnotations)`. It appends each visible annotation's appearance,
  wrapped in `BeginAnnotation`/`EndAnnotation` with pdf.js's `BBox`/`Matrix`→`Rect` mapping. The display and print
  intents follow the `Hidden`, `NoView`, `Print` and `NoZoom`/`NoRotate` flags.
- Rendering in `PageRenderer` and the viewer, PostScript `PrintToFile`, and the PNG/JPEG export all go through the new
  list. Text extraction and search do not include annotation text, as today.

**Exit:**

- `annotation_hidden_noview.pdf` and the `annotation-*.pdf` files render their appearances.
- The render comparison against `PdfEngine/corpus/reference` is re-run. Every page whose result changed is listed in
  this plan, as either *improved* (native also drew it) or *regressed*, and regressions are fixed.
- The engine tests pass on net8.0 and net48.

### 2. Field model (engine, read only)

- Add `Forms/AcroForm` and `Forms/FormField`:
  - the field tree from `/AcroForm /Fields`, with cycle protection and depth limits as in `PdfLimits`;
  - inheritable `FT`, `Ff`, `V`, `DV`, `DA`, `Q`, `MaxLen`, `Opt`, `TI`, `I`;
  - full names joined with `.`;
  - widgets linked to their page through `/P`, or found by scanning `/Annots`;
  - radio and check box on-states read from the `/AP /N` keys;
  - document-level `DA`, `DR`, `NeedAppearances` and `SigFlags`.
- Add `HasXfa`. Detect forms that have no `/Fields` but do have widget annotations (pdf.js "orphan fields").

**Exit:** for the corpus subset, field names, types, values and widget pages match pdf.js's `fieldObjects`. An Opus
reviewer checks them against the pdf.js code paths, not against xpdf. The fixtures pass.

### 3. Setting values and generating appearances (engine)

- Port `default_appearance.js`: parse and create `/DA`.
- Port `_getAppearance` for text (single line, multi-line wrapping, comb, quadding `Q`, auto font size `0`, padding,
  clipping), combo box and list box (selection highlight, scroll to `TI`).
- Check boxes and radio buttons set `/AS` and `/V`. Radio kids are kept consistent. `RadiosInUnison` is honoured.
- Fonts come from `/DR`. Standard 14 font metrics are already in the engine. Text the DA font cannot encode falls back
  to a font added to the appearance resources, as pdf.js does with `FakeUnicodeFont`. Phase 0 decides whether to port
  that or to embed a subset of a substitute font. Without a working fallback, the API would have to reject such text
  with an error.
- Add `ResetForm`: `/DV`, or empty/Off when there is none, honouring the `/Fields` and include/exclude `/Flags`.

**Exit:**

- Generated appearance streams match the oracle strings from Phase 0 (after normalising numbers).
- Rendered fields match pdf.js reference renders of the same values for the `annotation-tx*`, button and choice
  fixtures, within the corpus tolerance (≤0.5% of pixels over 16/255 and SSIM ≥ 0.98).

### 4. Writer: incremental save and flatten (engine)

- Add `Writing/PdfSerializer`, ported from pdf.js `writeObject`: names, strings (literal or hex), numbers with
  pdf.js's formatting, arrays, dicts and streams with `/Length` recomputed.
- Add `Writing/IncrementalUpdate`, ported from pdf.js `incrementalUpdate`:
  - xref table or xref stream to match the source;
  - `/Prev`, `/Size`, `/Root`, `/Info`, `/Encrypt`, and a new second `/ID` element;
  - compressed-object sources;
  - files with a broken xref that were opened through reconstruction (save after reconstruction).
- Encrypt new objects as described in decision 5. Check that RC4, AES-128 and AES-256 encrypt correctly, by encrypting
  and decrypting again with the engine's own reader.
- Add flattening:
  - for each widget on a page, a form XObject built from its current appearance is added to the page resources, and
    the content is appended as `q cm /FlatN Do Q`;
  - the widgets are removed from `/Annots`;
  - the fields are removed, and `/AcroForm` is cleared or removed;
  - signature fields are flattened like the others only when the option `IncludeSignatures` is set. By default they
    keep their field and signature.
- Add `Save` with temp-file replacement. Verify that the engine does not keep the source file open.

**Exit:**

- **Round trip:** load, set values, save, reload with the engine, and check the values and appearances. This passes for
  every fixture variant (xref kinds × encryption) and for the corpus subset.
- **Byte checks:** the original bytes are an unchanged prefix of the saved file. The new xref offsets point to
  `n 0 obj`.
- **Flatten:** the flattened output renders the same as the filled output, within tolerance, and has no `/AcroForm`
  fields.
- **Independent check:** the saved files open in a second, independent reader. pdf.js at the pinned commit is run from
  a test helper with Node, if the build is practical. Otherwise `qpdf --check` is used where installed, and the test
  is skipped where it is not.

### 5. Library API (PdfViewerLibrary)

- Add the interfaces and model types from the sketch above, with XML docs.
- Implement them in `Wrapping/Managed` over the engine, with thread safety consistent with `ManagedPages.SyncRoot`.
- Add `FieldChanged` and `SubmitRequested`. Push button actions run `ResetForm` and raise `SubmitRequested`; other
  actions are ignored.
- After a value changes, the render caches of the affected pages are invalidated, including thumbnails.
- Add `IPdfFormDocument` and `PdfViewerControl.Form`. `IPdfWrapper` stays unchanged.

**Exit:**

- API tests in `PdfViewerLibrary.Test`, xUnit, cover every member: success, read-only, invalid option, MaxLength,
  encrypted save, and save over the open file.
- The full test suite passes on net48 and net10.0-windows.

### 6. Viewer filling (PdfViewerControl, PageViewer, PdfViewer form)

- Hit-test widgets under the mouse using the page's user↔device transform (the existing `PointDevToUser`). The cursor
  changes over editable fields. The tooltip shows `/TU`.
- Clicking a text or choice field opens the floating editor, sized to the widget, at the current zoom and rotation.
  - Enter (single line) or focus loss commits; Esc cancels.
  - Tab and Shift+Tab move through the page's tab order (`/Tabs`: R, C or S, otherwise widget order) and across
    pages, scrolling the view.
- Check boxes and radio buttons toggle on click and on Space when focused.
- An optional field highlight draws a translucent overlay on fillable widgets. It is off by default and exposed as a
  property.
- Read-only fields are not editable. Required fields have no special behaviour in v1; the API exposes the flag.
- Add Save and Save As to the `PdfViewer` form, including a Flatten option in the Save As dialog. The title shows a
  dirty marker. The form asks before closing or opening another file when there are unsaved changes.
- Localised strings go in the existing `.resx` satellites (en, it, es).

**Exit:**

- UI tests, using the off-screen pattern of `DialogTests` and `ManagedUiTests`: open a fixture, click a text field,
  type, Tab to the next field, toggle a check box, pick a combo value, save, reload, and check the values.
- A manual check on `annotation-text-widget.pdf`, `annotation-choice-widget.pdf` and a large corpus form, recorded in
  this plan.
- No new P/Invoke or hooks: verified by searching the diff.

### 7. Hardening and documentation

- Add form PDFs and the saved outputs to the fuzz seeds (`Fuzz/FuzzSeeds.cs`). The writer must never throw anything
  but engine exceptions on fuzzed input, and saving after fuzzing must produce a file the engine can read back.
- Check performance on a large form (hundreds of fields): opening, hit-testing and saving each stay under 200 ms on
  the dev machine, or the measured numbers are recorded with a justification.
- Docs:
  - the `PdfViewerLibrary/README.md` forms section;
  - `CLAUDE.md` (engine `Forms`/`Writing` namespaces, how to run the form tests);
  - `DIFFERENCES.md` for limits: no JavaScript, no XFA, no signing.

**Exit:**

- The fuzz tests are green.
- The performance numbers are recorded.
- The docs are merged.
- `feature/acroforms` is merged into `develop`. Because `PdfViewerControl.cs` will conflict with
  `gtk-windows-forms`, coordinate the merge order with that branch.

## Execution

- **Agents:** coding by Sonnet agents, review and orchestration by Opus, at most 5 agents at once. Each task runs in its
  own worktree branched from `feature/acroforms` and is merged back with `--no-ff` after review. The worktree and branch
  are deleted after the merge.
- **Dependencies between phases:**
  - Phase 0 comes first.
  - Phases 1 and 2 run in parallel.
  - Phases 3 and 4 run in parallel once Phase 2 is merged (Phase 4's serializer and xref writer do not need Phase 3;
    its flatten step does).
  - Phase 5 starts after Phase 2. It needs Phases 3 and 4 to finish.
  - Phase 6 needs Phases 1, 3 and 5.
  - Phase 7 comes last.
- **C# constraints:**
  - The engine and the library build for `net40;net45;net6.0-windows;net8.0-windows;net10.0-windows`. No `Span`,
    `Memory`, `ValueTuple`, `IReadOnly*` or `async`.
  - The engine's `Forms` and `Writing` code must not use `System.Drawing`, so that the cross-platform plan's `net10.0`
    engine keeps working.
- **Commits:** at every milestone, staging only the changed files. No AI attribution in commit messages. No pushes.

## Risks

| Risk | Mitigation |
|---|---|
| Drawing annotations changes renders across the corpus, and some reference outputs may not include annotations. | Phase 1 exit: every changed page is classified against the native reference before merging. |
| Text the field's font cannot encode (CJK, Arabic) produces wrong appearances. | Phase 3 fallback font. Without one, an explicit `ArgumentException` rather than silent corruption. |
| Writer bugs corrupt user files. | Incremental-only design, temp-file replacement, a round-trip test for every fixture, an independent reader check, and fuzzing. |
| Merge conflicts with `gtk-windows-forms` in `PdfViewerControl`/`PageViewer`. | Keep the form UI in new files (`Controls/FormFieldEditor.cs`, `Controls/FormHitTester.cs`), touch the existing controls minimally, and merge after or rebase onto that branch. |
| Signed documents: users may expect signatures to stay "valid". | Document that any save invalidates the signed state ("modified after signing"); flatten keeps signatures by default. |

## Results (2026-12-19)

Phases 0 to 7 are done on `feature/acroforms`. The one open exit item is the merge into `develop`, which waits for the
user's go-ahead and has to be ordered with `gtk-windows-forms`.

Final verification on `feature/acroforms`:

- `PdfEngine.sln` builds with 0 errors.
- Engine tests: 4517 passed, 4 skipped and 0 failed, on net8.0 and on net48. The skips are opt-in generators and the
  gated fuzz campaign.
- Library: MSBuild Release builds with no errors. `PdfViewerLibrary.Tests` passes 537 of 537 on net10.0-windows, run
  with the pdf.js corpus available.

### Per phase

- **0. Fixtures and oracles.**
  - `FormPdfBuilder` builds the engine fixtures, and `TestPdfBuilder.BuildForm` / `EncryptedPdfBuilder.BuildForm` build
    the library ones. Variants: xref table, xref stream with object streams, and no encryption, RC4-40, RC4-128,
    AES-128 or AES-256.
  - `PdfEngine/corpus/forms.json` lists 42 files.
  - The plan's counts came from a byte scan. The engine finds 5 signature PDFs (not 6) and 9 readable encrypted forms
    (not 10); `poppler-395-0-fuzzed.pdf` and `poppler-742-0-fuzzed.pdf` are unreadable.
  - The oracle data comes from the pinned pdf.js, run in Node by `PdfEngine/tools/pdfjs-harness`, and is stored in
    `PdfEngine/corpus/pdfjs-oracle`.
- **1. Annotation drawing.** `Page.GetOperatorList(intent, includeAnnotations)` draws appearances on screen, in
  PostScript and in the managed adapter. The reference comparison (`PdfEngine/corpus/ANNOTATIONS-COMPARE.md`) found
  1 file improved (`issue17215.pdf`), 0 regressed and 91 unchanged. The `annotation-*.pdf` files have no reference
  renders, so `AnnotationDrawingTests` checks them by pixel position.
- **2. Field model.** It matches pdf.js `fieldObjects` and widget data for all 50 comparable oracle files, with 0
  differences and an empty allow-list that is enforced both ways. Orphan widgets and XFA dataset values (`bug1815476`)
  are handled.
- **3. Values and appearances.** All 56 oracle appearance cases and all 22 save-corpus cases match after normalising
  numbers. See the deviations below for how the pixel exit criterion was handled.
- **4. Writer and flatten.**
  - The writer_spec bytes match exactly.
  - Round trips pass for every fixture variant (xref kinds × encryption) and for the corpus subset. The 11
    password-protected corpus files are skipped there, as an explicit list, so encryption is covered by the fixtures.
  - The independent reader is the pinned pdf.js through `check.mjs`, used by `AppearanceSaveCorpusTests` and
    `FormFlattenTests`. Those tests skip when Node or the submodule is missing.
- **5. Library API.** `IPdfFormDocument`, `IPdfForm`, `IPdfFormField` and `IPdfFormWidget` are implemented in
  `Wrapping/Managed`, along with `PdfViewerControl.Form`. The API tests are `PdfFormTests`.
- **6. Viewer filling.**
  - Implemented in new files: `FormHitTester`, `FormTabOrder`, `FormFieldEditor`, `FormFillController` and the
    partials `PdfViewerControl.FormFilling.cs` and `PdfViewerControl.FormSave.cs`.
  - Save, Save As with a Flatten option, a dirty marker, and prompts before close and before load.
  - No new P/Invoke, hooks or HDC.
  - UI tests: `FormFillingUiTests`, `FormSaveUiTests` and `FormHitTesterTests`.
- **7. Hardening and docs.** The fuzz, performance and docs results are below. The docs are the README Forms section,
  `CLAUDE.md`, and `DIFFERENCES.md` (form limits).

### Manual check replaced by an automated test

The Phase 6 manual check is now `FormCorpusUiTests`. It runs on `annotation-text-widget.pdf`,
`annotation-choice-widget.pdf` and the largest form in `forms.json`. For each file it:

- enumerates the fields;
- hit-tests and renders page 1;
- tabs through the fields;
- fills, saves and reloads.

It found no bug. It skips with a message when the pdf.js corpus is missing (`PDFENGINE_PDFJS_DIR`). Real keyboard focus
in a visible window is still only covered by reflection-driven events.

### Fuzzing

`Fuzz/FormFuzz.cs` adds a form target, and form seeds make up 12% of the generated cases. The seeds are the fixture
variants, corpus forms, and saved and flattened outputs.

- **What a case does:** it fills every field, saves, saves flattened, resets, saves again, and reopens every output.
  Only engine exceptions may escape. `SetValue` validation errors are allowed only when the engine's Forms code threw
  them.
- **Campaigns:** 5 campaigns, about 51,000 iterations in total. They found 7 bugs in `Forms/` and `Writing/`:
  - widget and field type mismatch;
  - recovered xref above `/Size`;
  - object-number overflow;
  - generation out of range;
  - a huge `/Count` page scan;
  - unwritable values;
  - duplicate generations.
- **Result:** all 7 are fixed, each with a regression file in `Fuzz/Regressions/form-*.pdf`. The final campaign ran
  15,000 iterations with no failures.
- **Normal test runs** use 250 deterministic form cases. Set `PDFENGINE_FUZZ_FORM_ITERATIONS` (optionally
  `PDFENGINE_FUZZ_FORM_SEED` and `PDFENGINE_FUZZ_FORM_OUT`) to run a campaign through the `FormFuzzCampaign` test.
- **Not fixed:** two reader limitations in `Core/`, listed under open items.

### Performance

The fixture has 600 widgets and 480 fields on 10 pages. Medians on the dev machine (net8.0, Release, warm, 7 runs);
the two numbers are from the coder's run and the reviewer's run.

| Operation | Median |
|---|---|
| Open + enumerate fields | 50 to 63 ms |
| Set one value + regenerate its appearance | ≤ 0.1 ms |
| Incremental save, 1 value / 200 values | 0.6 to 1.0 ms / 20 to 25 ms |
| Flattened save, untouched / 200 values | 32 to 38 ms / 40 to 50 ms |
| Library `GetWidgets(page)`, 60 widgets | 0.1 ms |
| Library hit test, per call on 60 widgets | 0.5 to 1.1 ms |

Everything is well under the 200 ms target. The tests assert a 1000 ms bound so they stay stable on slower machines.

### Deviations from the plan or from pdf.js

- **Phase 3 pixel exit:**
  - pdf.js cannot render to a canvas under plain Node, so appearances are compared as streams, not as pdf.js pixel
    renders.
  - The engine's own renders are checked with `RenderCompare` inside the widget rectangles.
- **Radios:** when the last radio of a group is turned off, the saved `/V` becomes `/Off`. pdf.js leaves it unchanged.
- **Text the font cannot encode:**
  - On screen, it is drawn with the fallback font, using Helvetica glyph widths because there is no canvas to measure
    with.
  - When saved, it gets no appearance, and `/NeedAppearances` is set instead.
  - With flatten on, such a field is left in the file.
- **Inline `/AcroForm`:** `/NeedAppearances` is written through a new catalog object; pdf.js skips this case.
- **Flatten:**
  - A visible widget without an appearance is removed without drawing anything.
  - Flatten uses the display intent.
  - A widget is kept when its page has unbalanced `q`/`Q`, when its page's `/Annots` does not list it, or when it is a
    `/PMD` barcode.
  - Flattened widgets end up below the annotations that stay on the page.
- **Read-only:** `IsReadOnly` is the ReadOnly flag or a document permission that forbids filling forms. `Reset` and the
  ResetForm action also reset read-only fields, as PDF 32000-1 12.7.5.3 and pdf.js do.
- **Out-of-range page index:** `Catalog.GetPageDict` now throws `PageIndexNotFoundException`, a `PdfException`
  subclass. One ported test was changed to expect it.

### Open items (not blocking)

- **Reader (`Core/`) limitations found by fuzzing:**
  - An encrypted file whose xref is rebuilt by recovery can decrypt objects with the wrong key.
  - In a damaged object stream, which objects can be read depends on the order they are read in.
- **Tests that are weaker than they look:**
  - The dispose-detach test in `FormSaveUiTests` cannot catch a regression, because WinForms already unhooks the
    handler when the control leaves its parent.
  - `FormCorpusUiTests` tabs through `MoveFocus` directly rather than real key events.
- **Library hit test:** it converts every widget rectangle on each call. It is fast enough at 600 widgets, but could
  be cached.
