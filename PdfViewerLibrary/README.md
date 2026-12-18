PdfViewer Library

Copyright: Copyright (c) Piero Viano. All rights reserved.
Company: AutoInform

## PDF engines

The library has two engines behind the same `IPdfWrapper`/`IPdfPage` interfaces.

- **Managed** (the default): a C# engine. It needs no native code: the native assemblies are never extracted or loaded.
- **Native** (deprecated): the original xpdf-based C++/CLI engine. It is kept selectable as a fallback for one release and
  will be removed in the next major version. The `Wrapping.x86` and `Wrapping.x64` types and `AssemblyLoader` are marked
  `[Obsolete]` (a warning, not an error).

Select the engine with the application setting `PdfViewerLibrary.Engine` (`Managed` or `Native`; a missing or unknown
value means `Managed`):

```xml
<appSettings>
  <add key="PdfViewerLibrary.Engine" value="Native" />
</appSettings>
```

or in code, before the first viewer, wrapper or helper is created. An assigned value wins over the setting:

```csharp
PdfWrapperCreator.Engine = PdfEngineKind.Native;
```

`new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Managed)` returns a wrapper of a specific engine whatever
`PdfWrapperCreator.Engine` says. The native assemblies are extracted to `%USERPROFILE%\PdfViewerLibrary\` and loaded
only when the native engine is first used.
