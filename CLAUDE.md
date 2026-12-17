# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A Windows-only WinForms PDF viewer library (`Net4x.PdfViewerLibrary` NuGet package) built on xpdf. It has two layers:

- **`PdfLibNet/`**: native code (C/C++), with its own build. It holds vendored xpdf (`XPdfWin`), FreeType, LibJpeg, LibOpenJpeg and ZLib, plus `AfPdfLib`. On top of these sits `PdfLibNet/PdfLibNet`, a C++/CLI wrapper (`PDFWrapper`, `PDFPage`, `OutlineItem`, ...). It is built four times: x86/x64 × .NET Framework/.NET Core (`PdfLibNet*.sln`), producing `PdfLibNet32.dll`, `PdfLibNet64.dll`, `PdfLibNet32.NetCore.dll` and `PdfLibNet64.NetCore.dll` (plus `ijwhost.dll` for .NET Core) under `PdfLibNet/Bin_*` and `PdfLibNet/NetCoreBin_*`. `PdfLibNetLibrary` (C#) packs these into the `Net4x.PdfLibNetLibrary` package.
- **`PdfViewerLibrary/`** (C#): the managed library that consumers use. It targets `net40;net45;net6.0-windows;net8.0-windows;net10.0-windows`.

Treat the vendored third-party sources under `PdfLibNet/` as upstream code. Do not reformat or "clean up" them.

## Build and test

Everything needs Windows, MSBuild and the C++ toolchain (for `PdfLibNet`).

- Full build: `Build.bat` at the root. It builds `PdfLibNet` first, then `PdfViewerLibrary.sln`, using `Configuration`, which defaults to Release. **Warning:** its last lines run `git add -A`, `git commit -a --allow-empty-message -m ''` and `git push`. Do not run it as part of a task. Run the MSBuild steps yourself instead.
- Managed only, when the native DLLs and packages are already available:
  ```
  MSBuild.exe PdfViewerLibrary.sln -t:restore -p:RestorePackagesConfig=true
  MSBuild.exe PdfViewerLibrary.sln -m -p:Configuration=Release
  ```
- Tests are in `PdfViewerLibrary.Test/PdfViewerLibrary.Tests.csproj`. They use xUnit and NSubstitute and target net48:
  ```
  dotnet test PdfViewerLibrary.Test/PdfViewerLibrary.Tests.csproj
  dotnet test PdfViewerLibrary.Test/PdfViewerLibrary.Tests.csproj --filter "FullyQualifiedName~HexEncodingTests"
  ```
  Test parallelization is disabled for the whole assembly (`TestCollectionBehavior.cs`) because the library keeps process-wide static state. `TestRecognizePdf` needs the native PdfLibNet DLLs at runtime. The other tests are pure managed unit tests.
- `PostBuild.bat` generates Doxygen and CHM docs into `Docs/`. It expects Doxygen and HTML Help Workshop at fixed `C:\Program Files` paths.

## Build configuration

- Versions of the internal `Net4x.*` dependencies come from MSBuild properties in `Directory.NuGet.props` (`PdfLibNetVersion`, `UtilityLibraryVersion`, `InputBoxLibraryVersion`, ...). They are referenced as `$(XxxVersion).$(VersionBuildSuffix)`, which is a floating `*`. Change a version there, not in the `.csproj` files. `PdfLibNet/` has its own `Directory.Build.Props` and `Directory.NuGet.props`.
- `VersionSuffix` is generated from the date (`yyDDD`). Every library project packs on build (`GeneratePackageOnBuild`) into the root `Packages/` folder. `NuGet.config` also uses that folder as the `Local` feed, so locally built `Net4x.*` packages are restored from there.
- All assemblies are strong-named with `PdfViewerLibrary.snk` through `Signing.props`. `InternalsVisibleTo` must use `$(PdfViewerLibraryPublicKey)`, as in `PdfViewerLibrary.csproj`.
- The project and nested `Directory.Build.Props`/`.Targets` files conditionally import `Net4x.NuGetUtility` build files from the NuGet package root. Its build step (`NuGetUtility.exe -Prepare`) **rewrites tracked files during every build**: `Directory.NuGet.props` and the nested `Directory.Build.*` files, to match the central `%USERPROFILE%\NuGetUtility\Directory.Nuget.Props`, for example to bump `NuGetUtilityVersion`. It also deletes the packages it builds from the global NuGet cache, so restore again before cleaning or building. Changes to those files after a build come from the tool, not from someone editing them by hand.

## Managed architecture

- **Native loading** (`Utility/AssemblyLoader.cs`): the native C++/CLI DLLs and `PdfLibNetLibrary.dll` are embedded resources of `PdfViewerLibrary.csproj`, linked from `..\PdfLibNet\Bin_*`. So the native build must exist before the managed project can build a working package. At runtime they are extracted to `%USERPROFILE%\PdfViewerLibrary\` and loaded with `Assembly.LoadFrom`. An `AssemblyResolve` handler maps the `PdfLibNet32/64[.NetCore]` and `PdfLibNetLibrary` names to the loaded assemblies. `X64Detector.Is64BitProcess` (`IntPtr.Size`) picks 32-bit or 64-bit. The .NET Core variant is chosen with `#if NET5_0 || NET6_0`, which is exact-version symbols only. Keep that in mind when changing loading for the net8/net10 targets.
- **Wrapping layer** (`Wrapping/x86` and `Wrapping/x64`): two parallel sets of near-identical classes (`PdfWrapper`, `PdfPage`, `OutlineItem`, `PageLink*`, ...). They adapt the `PDFLibNet32.*` or `PDFLibNet64.*` native types to the bitness-neutral interfaces in `Interfaces/` (`IPdfWrapper`, `IPdfPage`, ...). A change to one side almost always has to be mirrored in the other. `Utility/PdfWrapperCreator` builds the correct `IPdfWrapper` by reflection over `AssemblyLoader.Assembly`.
- **Consumers** code against the interfaces and the facades: `Controls/` (`PdfViewerControl`, `PDFViewerCtrl`, `PageViewer`, `PDFImagesThumbView`), `Forms/` (`PdfViewer` and dialogs), and utilities such as `PdfToTextUtility` and `PdfToImageHelper`, which have implementations in `Internals/`.
- UI strings are localized through `.resx` satellites (`*.it.resx`, `*.es.resx`, `*.en.resx`) and `Resources/UIStrings.resx`.
- Sample apps: `PdfViewer/PdfViewer.Reference.csproj` (in the solution, references the project) and `LoadStream/`. `PdfViewer/PdfViewer.csproj` (in `PdfViewer.sln`) references the published NuGet package instead.
