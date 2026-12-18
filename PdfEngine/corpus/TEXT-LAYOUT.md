# Text layout rules and their evidence

Code: `src/PdfViewerLibrary.Engine/Text/`. Everything here is derived from the recorded outputs in `PdfEngine/corpus/reference`
(no source of the engine being replaced was read). Constants are in `TextLayoutOptions`.

## Words
- A glyph run ends a word at: a space glyph, a change of direction, a font size change above 10 %, a baseline shift above 0.3 em,
  a gap above 0.15 em, a backward jump above 0.5 em. Evidence: `words-*.json` of `_testpdfbuilder`, `rotation`, `issue2948`.
- Bounds: x, y, width, height are each truncated to int (133.3 / 61.4 -> 133 / 61). Height is (ascent - descent) times size
  (Helvetica 24 pt -> 22); y is the baseline minus the ascent.
- The recorded word lists lack the first word of each page and end with an empty word. The new engine returns the first word and no trailing empty word. This is a deliberate behaviour change for `IPdfPage.WordList` consumers (decision for the orchestrator: keep the native quirk or the fix).
- Words are in row-major reading order, also across three text columns (`perf_text_*`).

## Rotation
Bounds are in displayed page space. Layout runs in a frame turned so the dominant text direction (most characters) is left to
right: `_testpdfbuilder/2` (/Rotate 90, content stored horizontally) and `rotation/2` (/Rotate 90, text displayed
horizontally) both read as ordinary lines, so the page /Rotate alone does not decide the frame.

## Physical layout (`Text`, `ExportText(true)`)
- Rows: words with baselines within 0.3 of the smaller font size.
- Blank lines between rows: clamp(floor((dy / previous row size - 1.15) / 0.9), 0, 4) (empirical fit; cap 4).
- Words closer than 0.7 em are glued with one space (observed glue up to 0.63 em, breaks from 0.75 em).
- Otherwise column = round((x - x0) / pitch), at least cursor + 1; x0 is the leftmost word of the page.
- Stripes: the x-extents of all segments merge into stripes; a stripe starts at least 3 columns after the end of the previous
  stripe text even on another row. Evidence: the invisible 1 pt "Powered by TCPDF (www.tcpdf.org)" (32 chars) at the
  bottom left of `alphatrans`, `blendmode` pushes all text to column 35.
- Pitch (points per column): from the dominant (font, size) group by character count: font table mean advance times size
  (Helvetica 0.5428, mean of 315 widths: 9 pt -> 4.88, matches `radial_gradients/1`, `/3`), else the group's mean advance
  with spaces (embedded truetype 3.45, type1 4.1, cff 3.4). Unexplained: `radial_gradients/2` 5.45, `/4` 4.63, `/5` 4.55,
  std14 perf page 3.62.
- Page text ends with `\r\n\f`; an empty page is `\f`; lines are CRLF separated.

## Reading order (`ReadingOrderText`, `ExportText(false)`)
- Lines of a block are joined with a space, or CRLF when the font size changes by more than 5 % (11 -> 10 pt breaks).
- A block ends at a baseline gap above 4.2 times the previous row size (evidence: `nested_outline` heading/body in one block
  at 2.2 em, `perf_patterns_tiling_colored` repeated lines in one block, `standard_fonts` 4.7 em starts a block).
- A block is followed by a blank line; each page ends with `\f`.
- Dehyphenation (join `word-` + lowercase start) is implemented but OFF by default (`Dehyphenate = false`): no recorded word list ends in `-`, so the native behaviour is unknown. A reference PDF with a line-end hyphen and a lowercase continuation is needed before changing the default.

## Search (`TextSearcher`)
Semantics of `FindText/FindFirst/FindNext/FindPrevious` of `IPdfWrapper`: the page text is the words separated by one space; a
hit spans the words it touches, so a prefix match gives the bounds of the whole word (`Alph` in `Alpha`). Whole word means no
letter or digit is adjacent to the match. Without markAll only the first hit in the search direction is kept; with
stopOnFirstPageResults the document search ends after the first page with hits; backward goes from the last page (or the given one)
to the first and lists hits reversed.

## Input of the layout: one item per painted glyph, reference unicode (text fidelity pass)
- `PageText.Extract` no longer feeds the pdf.js text items (they merge runs and hide the gaps between them, e.g. two `Tj` of
  one line become one item with a space and a width that includes the gap; `radial_gradients/1` columns). The evaluator records one
  single glyph `TextItem` per painted glyph (`TextContentOptions.GlyphItems`: origin with the text rise, advance along the writing axis,
  font, whitespace glyphs included), `TextContentToChars` turns each into a `TextChar` with its real position and advance.
- Ligatures and presentation forms stay as in the font (`DisableNormalization`): the reference keeps U+FB01 in `paragraph_and_link`.
- `NativeUnicode` (`TextContentOptions.GlyphUnicode`) maps the pdf.js text of a glyph to what the reference reports. A dropped glyph still advances.
  - Type 3 glyphs whose name is not in a standard encoding or `gNN` give no text (`square`, `triangle`, `rect` in `simpletype3font`,
    `Type3WordSpacing`, `ContentStreamNoCycleType3insideType3`: reference page is empty; `/gNN` names in `perf_text_type3_*` do give text).
  - Type 0 fonts without a `/ToUnicode` give no text, embedded (`cff_bluescale_small_zones`, `complex_ttf_font`: reference empty, pdf.js
    gives private use code points of plane 16 and glyph-cmap text) or not (`perf_text_cjk_nonembedded`, GBK-EUC-H, UniJIS-UCS2-H).
  - Symbol pieces U+239B..U+23AE map to the Adobe private use code points F8EB..F8FE (`issue2833`: U+23A8 -> U+F8F2, U+23A9 -> U+F8F3 measured;
    the other pieces follow the same Adobe list and are NOT confirmed by the corpus).
- Word box height of an embedded font is (Ascent - Descent) of its FontDescriptor times the size, top = baseline - Ascent times the size
  (`recursiveCompositGlyf` 800/-200 -> 70 at 70 pt; embedded ArialMT subset 1040/-325 -> 16 at 12 pt; Type 0 fonts use the descendant's descriptor).
  Fonts that are not embedded keep the standard metrics (Helvetica 0.92 factor matches); the non-embedded `TimesNewRomanPSMT` of `rotation` gives
  10 at 12 pt (ascent about 0.56-0.64 em), not derivable from its descriptor (891/-216): open.
- Type 3 fonts have no ascent/descent: the defaults 0.8/-0.2 are used (the style carries NaN).

## Right to left
A segment (words glued by single spaces) whose words are all right to left (Arabic/Hebrew letters, no Latin letter or digit) is written in
logical order: words in reverse order, each word's characters reversed, the run wrapped in U+202B ... U+202C (counted in the segment length).
Evidence: `ArabicCIDTrueType` (the word list keeps the visual order, left to right, as before). Mixed runs are not modelled.

## Pitch (second pass)
- Fonts without a width table (embedded fonts): pitch = total width / total characters of the glued segments (a segment is words closer than
  `GlueGap`, one space between words); the mean advance of the glyph groups was 1.5 to 2.5 % too small (type1 4.068 vs fitted 4.115-4.155).
  `perf_text_type1`, `perf_text_type3_bitmap` (first column) improve; `perf_text_cff` fits 3.40-3.41 (rule gives 3.35).
- Standard fonts keep the font table rule (`radial_gradients/1`, `/3` fit 0.5428 times the size).
- Not derivable yet: `perf_text_truetype` and `cid_truetype` fit 3.43-3.46 (rule 3.60), `standard14` 3.615-3.625 (3.64), `radial_gradients/2,4,5`,
  `shading_extend`. The per-line mean ratio (width / characters of each segment, averaged) matches type1 (4.124 in 4.115-4.155) and cff (3.401),
  not the others.

## Black-box findings (native engine run on synthetic PDFs through `PdfViewerLibrary`, Native engine; no source read)
Courier/Helvetica 10 pt probes, lines starting at x = 100:
- Two words on a line: gap up to about 6 pt (Courier) -> one space; beyond about 10 pt -> exactly 3 spaces, however far apart (x = 140 ... 450 all give 3).
  A word beyond the right end of every other text above gets column (longest line chars) + 3: `"X" * 30` then `A` at 100, `B` at 300 / 350 / 400 / 450 -> B at column 33.
- A word that lies within the x extent of the line(s) above is placed by x: column = (x - x0) / pitch. Courier 10 (advance 6): B at x = 250, 300, 400, 430 -> columns 25, 33, 50, 55 (16 for 200).
  Helvetica lines of `x` (5 pt each): 20, 30, 40, 60, 66 for x = 200, 250, 300, 400, 430 -> pitch exactly 5.0; lines of `i` (2.222): B at 300 -> column 90.
  So the pitch is a property of the text lines, not of a font table: with `i`*100 and `W`*30 lines the pitch is 2.22, with `i`*50 the B is placed after the end
  of the `i` line (column 53 = 50 + 3).
- With lines `i`*60 and `W`*60 above, a word at x = 400 (inside the `W` line only) is at column 63 = 60 + 3 (`i`*61 -> 64, `W`*61 -> still 63): the stripe
  that decides is the narrowest line above, not the pitch mapping. This is what the stripe rule of "Physical layout" approximates; the exact rule is open.
- The first word of every page is missing from the native word list (`W||0|0|0|0` is the trailing empty word) - as recorded.
- Word box height of a non-embedded `TimesNewRomanPSMT` (descriptor Ascent 891, Descent -216) is 10 at 12 pt (ours 13): open (see above).

## Known unmodelled
CJK pages (`XiaoBiaoSong`, `SimFang-variant`: the reference reads the simple TrueType fonts with WinAnsi codes, pdf.js treats the Chinese font name as a
GBK composite font with other advances), mixed direction words (`issue2948`), faux bold text drawn 4 times with sub-point offsets (`bug900822`: the
reference reports each letter as its own word and de-duplicates the copies; the glyph items here are not de-duplicated), vertical stacks of rotated
words (`rotated`), nonlinear column mapping and column-major blocks in tables (`standard_fonts`), the pitch outliers above, word box heights of
non-embedded TrueType fonts.

## Limits of the evidence
- The corpus input is rebuilt from the recorded word boxes, with explicit space chars between adjacent recorded words, so word
  boundaries are given to the layout, not derived. The word-list rate measures ordering and bounds, not word breaking. The gap
  thresholds `WordBreakGap` (0.15 em) and `WordBackwardGap` (0.5 em) are therefore UNVERIFIED until real glyph positions from the
  evaluator are available.
- The pitch rule needs `TextChar.FontAverageWidth`; `TextContentToChars` sets it from the item's base font name (style FontFamily or
  a callback), so the integration path gets the same pitch as the corpus harness for standard fonts.

## Adapter notes (TextContentToChars)

- Vertical text (dir "ttb"): the advance runs along -t[2], -t[3] and the item Height is the advance length. The glyph box
  is still built from descent to ascent across the perpendicular of the advance, starting at the origin, so it is not
  centred on the vertical origin; vertical word boxes can be off by about half an em. Approximation, not verified against
  the corpus.
- RTL items: pdf.js reverses logical RTL runs to visual order and moves the origin to the left end, so `str` is already
  in visual order and the adapter places str[0] at the origin along +x.
- The end-of-line space char has zero extent along the text direction and sits at the end of the last glyph.
- Stripe pushes (physical layout) are capped at the text width in columns plus the longest segment plus one StripeGap,
  which keeps the output linear in the glyph count for staircase or diagonal content.

## Columns and font names (third pass)

- Word `FontName` is the PDF BaseFont as written (`IDJQBD+CourierNew,Bold-WinCharSetFFFF`, `TimesNewRomanPSMT`); standard fonts report their standard name. Evidence: all `words-*.json` of the corpus.
- Reading order: in a block of at least 4 rows, vertical bands crossed by no row (at least 2 pt wide, interior) are gutters; the words are read column by column (`perf_text_type1`,
  `perf_text_truetype`, `perf_text_cid_truetype`, `perf_text_type3_*`, all three-column pages). Applied only when each column averages at least 10 font sizes wide: narrower columns are table cells
  (`ShowText-ShadingPattern`, `perf_shadings_axial_radial`, `many_inferred_links`) and keep row order. A one-row block whose words are more than 2 font sizes apart is split into one block per group
  (`blendmode`, `radial_gradients`, `shading_extend`).

## Text gaps pass (Phase 3 closing), 2026-12-18

Every rule below was derived from several corpus files and from probes of the native engine as a black box (synthetic PDFs
through `ReferenceRecorder one`; no source read).

- **Column = floor((x - x0) / pitch)**, not round. Courier probe: x0 = 100, pitch 6, a word at x = 200 is column 16.
- **Stripe start.** A stripe starts exactly 3 columns after the end of the previous stripe, in both directions (it also moves
  left). Probe: `A` then `B` at x = 100, 300 or 500 on one line: `B` is always at column 4. Cap shown by `perf_text_truetype`,
  `perf_text_cid_truetype`, type 3 pages. The shift is still bounded by the page width in columns plus the longest segment, so
  the output stays linear in the glyph count.
- **Pitch of a standard (table) font** = width / characters of the segment with the most characters (Helvetica `W*30` alone: 9.44,
  `i*60`: 2.22). Fits `radial_gradients/1..5` (4.87, 5.01, 4.90, 4.70, 4.75). Embedded fonts keep the weighted segment mean.
  The font table mean (0.5428 em) only remains as the fallback.
- **Glue gap 0.66 em** (was 0.7): the 0.686 em gaps of `perf_text_truetype` / `perf_text_cid_truetype` break, 0.63 em glues.
- **Overlapping words in a row** (`perf_text_cff`, `perf_text_type1`, probes `a_all3`, `b_L2L3`, `h_all3`): words are chained in x
  order; a word joins the first chain whose end it follows within the glue gap and that it overlaps by at most 0.25 em
  (probe: 1.6 pt accepted, 2.7 pt refused at 8 pt, with a 1 pt floor for tiny fonts). A join that overlaps by more than 0.1 em
  has no space ("Meitalviallounka"). Chains that cannot join are packed into output lines sorted by right edge: each goes on the
  last line if it starts after its end, else on a new line BELOW; the overflow chain therefore shows as an extra line directly
  above the main line with no blank line between (the rows of `toritpholu`, `bertoor`).
- **Word box height of a font that is not embedded** = (AFM Ascender - Descender) times size, truncated; top = baseline - Ascender
  times size (Times-Roman 683/-217: 10.8 at 12 pt gives 10; Helvetica 718/-207, Courier 629/-157, Times-Bold 676/-205 agree).
  `rotation/1` "This" y = 102.

### Still open (page text), with the cause

- `perf_text_cff/1`, `perf_text_standard14/1`: the pitch of pages whose rows merge chains is not derivable. Fitted pitches under
  floor/round: cff 3.40, std14 3.615-3.625, truetype 3.43-3.46; the weighted mean gives 3.35, 3.606, 3.60, so the reference uses
  something else (font program metrics instead of /Widths is a hypothesis, not verified). Columns are off by one on a few rows;
  the overflow-line column of cff `luquada ka` (ours 56, reference 58) is also unexplained.
- `shading_extend/1`: pitch fits 5.775-5.815, the longest line gives 5.56.
- `standard_fonts/1..10`: nonlinear column tables.
- `ArabicCIDTrueType/1`: one right-to-left line one column off. `XiaoBiaoSong/1`, `SimFang-variant`: GBK TrueType fonts.
- `bug900822/1`: faux bold painted as several overprinted copies; our glyph items are not de-duplicated, the reference shows each
  letter once.
- `issue2948/1`, `issue6231_1/1`, `rotated/1`: graph labels and rotated vertical stacks with an unexplained column mapping.
