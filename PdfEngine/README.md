# PdfViewerLibrary.Engine

## Linux and macOS requirements (net10.0)

- ICU must be installed (for example `libicu-dev` or the distribution's `libicuNN`). SaslPrep (PDF 2.0 passwords) and NFKC text
  normalisation need it and break in globalization-invariant mode. Do not set `InvariantGlobalization` in a project that
  consumes the engine.
- Substitute fonts for non-embedded fonts are searched by file name in the usual font directories (`/usr/share/fonts`,
  `~/.local/share/fonts`, `/Library/Fonts`, ...). Liberation, Arimo/Tinos/Cousine, Noto CJK or WenQuanYi fonts are used when present.
