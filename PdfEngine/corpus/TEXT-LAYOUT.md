# Text layout rules and their evidence

Code: `src/PdfViewerLibrary.Engine/Text/`. Everything here is derived from the recorded outputs in `_PortCorpus/reference`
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

## Known unmodelled
Right to left and CJK pages, mixed direction words (`issue2948`), overlapping words from different fonts (`perf_text_cff`),
nonlinear column mapping and column-major blocks in tables (`standard_fonts`), the pitch outliers above.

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
