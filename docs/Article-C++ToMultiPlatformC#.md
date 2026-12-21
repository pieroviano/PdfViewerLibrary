# From C++ to Cross-Platform C#: Porting a PDF Viewer with AI-Assisted Development

## Introduction

In three days of December 2026 I replaced the native C++ engine of a seven-year-old WinForms PDF viewer with a pure C#
engine. It now runs on Windows, Linux and macOS, and it can fill and save PDF forms. My own written plan had estimated
the engine port alone at 8 to 11 months for one experienced engineer. AI agents (Claude Code) wrote most of the code,
working in parallel git worktrees. I wrote the specifications, made the decisions and reviewed the results.

This article explains how that worked in practice. It covers the starting point, the decisions that made the port
tractable and how the AI workflow was organized. It also explains why the test suite, not the AI, is what made the
result trustworthy. Finally, it covers what went wrong and what I would do differently.

The repository is `PdfViewerLibrary`, published as the `Net4x.PdfViewerLibrary` NuGet package, with a GTK sibling,
`Net4x.PdfViewerLibrary.Gtk`.

## The starting point: xpdf behind C++/CLI

The library dates from 2019 and had two layers. At the bottom sat `PdfLibNet`, a C++/CLI assembly (`PDFWrapper`,
`PDFPage`, `OutlineItem`) that wrapped vendored copies of xpdf 3.02, FreeType, libjpeg, OpenJPEG and zlib. It was built
four times: x86 and x64, each for .NET Framework and for .NET Core. On top sat the managed WinForms library, which
targets `net40` through `net10.0-windows`.

That design worked, but it had ongoing costs:

- **Four native builds.** Every change needed the C++ toolchain and produced `PdfLibNet32.dll`, `PdfLibNet64.dll`, their
  .NET Core twins and `ijwhost.dll`.
- **Run-time extraction.** The DLLs were embedded resources. At start-up an `AssemblyLoader` extracted them to the user
  profile, picked one by `IntPtr.Size` and hooked `AssemblyResolve`.
- **Duplicated adapters.** `Wrapping/x86` and `Wrapping/x64` were two near-identical sets of classes, so every fix had
  to be made twice.
- **Crashes instead of exceptions.** A malformed PDF could crash the whole process with an access violation.
- **Windows only, no ARM64.** C++/CLI exists only on Windows, and global mouse hooks, HDC drawing and the raw spooler
  tied the UI to Win32.
- **GPL.** xpdf is GPL, which limits how the package can be licensed.

One part of the design was already right, and the whole project depended on it. Consumers coded against
bitness-neutral interfaces (`IPdfWrapper`, `IPdfPage`, `IOutlineItem` and so on). Those interfaces, and the functional
tests behind them, were a ready-made contract for any replacement engine.

## The strategy: port from permissive sources, keep the contract

The first deliverable was a plan, not code: a file in the repository, `PdfLibNet-CSharp-Port-Plan.md`. I wrote it
with the AI and kept correcting it until every decision had its consequence written next to it. Four decisions shaped
everything that followed.

| # | Question | Decision | Consequence |
|---|---|---|---|
| 1 | Pure C# or P/Invoke over the native code? | Pure C# | No C++ toolchain; AnyCPU including ARM64; managed exceptions instead of crashes |
| 2 | Licence of the new engine | Apache-2.0 | No xpdf code may be translated: a translation of GPL code is a derived work |
| 3 | Target frameworks | Keep `net40` and `net45` beside `net6.0`+ | No `async` on net40, so the engine uses threads and events |
| 4 | Rendering quality | Match the old engine's output | The old renderer is a behavioural target, checked against reference images, never a source of code |

Many teams skip decision 2, and it matters even more when an AI writes the code. Ask a model to "convert this C++ to
C#" and it will happily translate GPL code line by line. So the port ran as a **clean room**:

- The main session had read the xpdf sources, so it only orchestrated and reviewed. It never wrote engine code.
- Coding agents were told never to open `PdfLibNet/`. Their sparse git worktrees left that folder out.
- The functional tests and the recorded outputs of the old engine defined the required behaviour. Its source code did
  not.

The new code came from permissively licensed projects, each pinned to a commit:

| Area | Ported from | Licence |
|---|---|---|
| Parser, cross-reference table, encryption, stream filters, fonts, content interpreter, colour, shadings, forms | pdf.js `src/core` (commit `79cabe36`) | Apache-2.0 |
| Anti-aliased rasterizer, PostScript output | PDFium with its bundled AGG 2.3 | BSD-3-Clause, AGG licence |
| Glyph hinting and rasterization | FreeType 2.4.3 (tag `VER-2-4-3`), taken from upstream | FTL |
| Text layout, HTML export | Written new against the recorded outputs | Apache-2.0 |

This is the key point of the whole project: the port was not a C++-to-C# translation. It reimplemented a fixed
interface. Mature open-source engines supplied the code, and the old engine was the judge.

The first plan did not include FreeType. Unhinted glyphs scored far below the agreed tolerance on dense text: SSIM 0.785
at 72 DPI on one corpus page. I amended the plan to port the hinters of FreeType 2.4.3, the release the native engine
bundled. The hinting mode for each font type was chosen by measurement.

## The AI workflow: plans, waves and a split of roles

The tool was Claude Code. Prompts were not what made it productive. Four pieces of structure around them were.

### 1. A `CLAUDE.md` with the facts of the build

The repository's `CLAUDE.md` holds the facts an agent cannot guess and a new colleague would also trip over:

- the exact `MSBuild` and `dotnet test` commands, and which suites need the native DLLs, the pdf.js submodule or a
  desktop session;
- traps: `Build.bat` ends with `git add -A`, `git commit -a` and `git push`, so an agent must never run it;
- build side effects: an internal NuGet tool rewrites `Directory.NuGet.props` on every build, so those diffs are
  expected and must not be reverted;
- conventions: strong naming, `InternalsVisibleTo` through an MSBuild property, xUnit with NSubstitute, and no test
  parallelization because the library keeps static state.

Whenever an agent went wrong because of the environment, the fix went into `CLAUDE.md`, not into a longer prompt.

### 2. Plans as files, with exit criteria

Each large piece of work had a plan in the repository: the engine port, the cross-platform build and AcroForms. Each
plan had phases, and each phase had an **exit criterion** that a test run could confirm or refute. The results went
back into the plan, including failures and anything not verified. A phase was done when its exit row read *Met*, with
evidence, not when an agent reported success.

### 3. Memory for decisions

Decisions made in conversation are lost when the context is compacted. Claude Code's file-based memory kept them: the
clean-room rules, the pinned commits, "at most five agents at once", and choices such as hinting glyphs with FreeType
or licensing the GTK package under LGPL-3.0. A new session started from those facts instead of rediscovering them.

### 4. Waves of parallel agents, with a model per job

The work ran in waves. Each wave split the open items of a phase into independent tracks. Each track got its own git
worktree and branch, so no two agents ever edited the same checkout.

| Role | Model | Responsibility |
|---|---|---|
| Orchestrator | Opus | Splits the work, writes the briefs, decides what to fix |
| Coder | Sonnet | Implements one track in one worktree, with tests, and commits |
| Reviewer | Opus | Reads the diff without the coder's context, looking for bugs and broken rules |
| Auditor | Opus | Re-runs the suites and checks every exit criterion |

One wave runs like this:

1. The plan in the repository lists the phases and their exit criteria.
2. The orchestrator splits the open items into tracks and writes a brief for each.
3. Coding agents work in parallel, one worktree each, and commit code with tests.
4. A reviewer reads each diff cold. Findings go back to a coding agent.
5. The tracks merge into an integration branch.
6. The auditor runs every suite and checks each exit criterion. If one is not met, its items go into the next wave.
   Once all are met, `main` is fast-forwarded and the results are recorded in the plan.

The cross-platform plan alone took seven waves.

Coding agents got the git rules too: small commits in the repository's style, stage only your own files, never push.
That keeps the history readable. Between 17 and 19 December 2026 the repository gained about 450 commits.

My part was the work no agent can do. I chose between trade-offs (keep a native quirk or fix it?) and checked the UI
by eye on Windows and Linux. I unlocked the workstation so that the GDI+ UI tests could run. And I pushed back when a
result looked too good.

## Tests as the oracle

AI writes plausible code quickly. Plausible is not correct, and a PDF engine has thousands of edge cases. The port
worked because every claim could be checked by something other than the model that made it.

**Recorded outputs of the old engine.** Before any engine code existed, the native engine ran over a corpus: the pdf.js
test PDFs at the pinned commit, plus a generated test PDF. Its page images at several DPIs, text, word lists and search
results are stored in `PdfEngine/corpus/reference`. Images are compared with a per-pixel tolerance and SSIM. Text must
match exactly unless the old output is a documented defect.

**Rules derived from evidence, written down.** The old engine's text layout was reverse-engineered from its outputs
only. `TEXT-LAYOUT.md` records each rule with the corpus page that proves it, for example "a gap above 0.15 em ends a
word", and it lists what remains unexplained. The evidence showed a native bug: the old word lists dropped the first
word of each page. The agent did not copy the bug silently. It flagged it as a decision for me.

**Differential tests against the real thing.** The FreeType hinters were checked against FreeType 2.4.3 itself
through a small C harness. For forms, a Node harness runs the pinned pdf.js sources and generates oracle data: field
values, generated appearance streams, and saved PDFs that pdf.js must be able to read back.

**Fuzzing.** Malformed PDFs are fed to the parser and to the form writer. Each crash becomes a regression test in
`Fuzz/Regressions/`. Because the engine is managed, a bad file now ends in an exception instead of a crashed process.

**CI on three operating systems.** A GitHub Actions workflow builds and tests on Windows, Ubuntu and macOS. It also
builds the GTK layer from source, because those packages are not on nuget.org.

These were the suite results at the end of the work, as recorded in the plans:

| Suite | Platform | Passed | Skipped | Failed |
|---|---|---|---|---|
| Engine (`net10.0`) | Windows | 4527 | 4 | 0 |
| Engine (`net10.0`, with ICU) | Linux | 4504 | 21 | 0 |
| WinForms library (`net10.0-windows`) | Windows | 598 | 1 | 0 |
| GTK library (`net10.0`) | Windows | 639 | 3 | 0 |

The engine is about 105,000 lines of C# in 303 files, and its tests are about 72,000 more. That ratio is deliberate.
With AI, tests are cheap to write, and they are the only thing that lets you trust the rest.

## Going multi-platform with GTK 4

With a managed engine in place, the next goal was a viewer that runs on Linux and macOS too. I already maintain
`Gtk4.Windows.Forms`, a WinForms emulation over GTK 4 (`Gtk.Windows.Forms.Base` and `Gtk.Drawing`). It defines the real
`System.Windows.Forms` and `System.Drawing` namespaces, so WinForms source code compiles against it.

### Spike first: let the compiler write the gap list

Phase 0 of the cross-platform plan wrote no feature code. It created the new project, linked every source file and
**recorded every compile error**. The result was 43 errors, grouped by root cause: missing GTK builds of internal
packages, dead `using` directives for the native wrappers, the global mouse hook library, and an engine with no
`net10.0` asset. That list replaced the guesses in the plan, and every later phase was estimated from it.

### One source tree, two projects

The GTK build is a separate project, `PdfViewerLibrary.Gtk` (`net10.0` only). It compiles the same files and leaves
out the Win32-only ones:

```xml
<PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <PackageId>Net4x.PdfViewerLibrary.Gtk</PackageId>
    <DefineConstants>$(DefineConstants);GTK</DefineConstants>
</PropertyGroup>
<ItemGroup>
    <Compile Include="..\PdfViewerLibrary\**\*.cs"
             Exclude="..\PdfViewerLibrary\bin\**;..\PdfViewerLibrary\obj\**;
                      ..\PdfViewerLibrary\Wrapping\x86\**;..\PdfViewerLibrary\Wrapping\x64\**;
                      ..\PdfViewerLibrary\UserActivityMonitor\**;..\PdfViewerLibrary\Platform\Windows\**;
                      ..\PdfViewerLibrary\Utility\GdiInterop.cs;..\PdfViewerLibrary\Utility\RawPrinterHelper.cs"
             Link="Shared\%(RecursiveDir)%(Filename)%(Extension)" />
</ItemGroup>
```

I rejected adding a `net10.0` target to the existing project. The GTK layer's build targets rewrite the consuming
`.csproj` and process its `.resx` files, and the two builds are different binary contracts: their controls derive from
`Control` types in different assemblies.

### A platform seam instead of `#if` everywhere

Platform behaviour goes through one internal interface, `IPlatformServices`. It covers mouse events, the activity
check, the zoom rubber band, printing and a few control quirks. The Windows implementation is the old code, moved
without changing its behaviour. Types that differ between platforms are split by file (`Platform/Windows/EngineBitmaps.cs`
and `Platform/Gtk/EngineBitmaps.cs`). An exit criterion of the plan was that the shared code contains exactly one
`GTK` condition:

```csharp
private static IPlatformServices Create()
{
#if GTK
    return new Gtk.GtkPlatformServices();
#else
    return new Windows.WindowsPlatformServices();
#endif
}
```

Some decisions came out of the Win32 inventory:

- **Global mouse hooks** became control-level `MouseDown`/`MouseUp`/`MouseMove` events. The handlers only ever needed
  events inside the page view.
- **The XOR rubber band** drawn through `CreateGraphics()` became an overlay painted in `OnPaint`.
- **HDC drawing** became `IPdfPortableRendering.DrawPage(Graphics)`. This is a new interface: `IPdfWrapper` stayed
  unchanged, so external implementers keep binary compatibility.
- **The engine** gained a `net10.0` target with no `System.Drawing` reference, plus managed PNG and JPEG encoders. The
  output is now byte-identical on every OS, so the screenshot baselines hold. The Windows targets keep GDI+.

### Fix the layer, not the consumer

The spike also found gaps in the emulation layer. `Image.Save` ignored the JPEG codec and quality, `LockBits` ignored
the requested pixel format, and `PrintDocument.Print()` was untested. The rule was to fix such gaps in
`Gtk4.Windows.Forms`, test first, and never to work around them in the viewer. The agents worked on both repositories
in the same waves.

### What it still does not cover

macOS builds and passes the engine tests in CI, but the GTK UI suite does not run there: GTK must own the process main
thread, and under `dotnet test` the test host owns it. Printing on GTK is tested to a PDF file and, on Windows, to
"Microsoft Print to PDF" by name. CUPS printers on Linux and macOS are not verified.

## Adding features on the new engine: AcroForms

The port paid off at once. Form filling had never been possible on the native engine, and it was built on the managed
engine in parallel with the GTK work. The plan fixed the scope up front: a public API, filling in the viewer, the core
field types, flattening on save, signature fields view-only, *ResetForm* handled and *SubmitForm* raised as an event.
JavaScript, XFA and signing were out of scope.

The approach matched the port:

- **Port from pdf.js**, at the same pinned commit: the field model, the appearance generation and the writer.
- **Saves are incremental only.** The original bytes remain an unchanged prefix of the saved file, which protects
  existing signatures and makes a bad save easy to diagnose.
- **The public API is additive.** A new `IPdfFormDocument` sits beside `IPdfWrapper`, which stays unchanged.
- **Oracles before code.** Phase 0 produced the fixtures and the oracle data and wrote no product code. The field model
  matched pdf.js on all 50 comparable oracle files. All 56 appearance cases and all 22 save-corpus cases matched after
  numbers were normalized. Round trips pass for every combination of cross-reference type and encryption.

## Lessons learned and pitfalls

**Define the contract before the code.** Stable interfaces and functional tests let the engine be swapped. Without
them the AI would have been guessing what "correct" means.

**Licensing is an engineering constraint.** An AI agent translates whatever it reads. If the source is GPL and the
target is not, set up a clean room: separate the sessions that have read the code from the sessions that write it,
and record where every ported file came from.

**Turn assumptions into facts with spikes.** The compile-error inventory and the paint-cost measurement took hours and
replaced weeks of speculation.

**Do not accept an agent's report as evidence.** Agents report success in the same confident tone as failure. Under
one headless Linux display, four UI tests failed and the agent first blamed the display. The audit marked that claim
"unverified". The real cause was the test's screen-capture helper, which could return a blank image on GTK. Only
independent re-runs, by a different model with no stake in the result, separate the two.

**The environment is the main source of friction, not the code.** GDI+ UI tests fail while the workstation is locked.
The WSLg compositor crashed under load. The engine needs ICU on Linux, and a build without ICU silently drops the
satellite assemblies. A build tool rewrites tracked files. Each of these cost time once, then went into `CLAUDE.md` and
never cost time again.

**Limit parallelism.** I started with eight agents and lowered the limit to five. Beyond that, merge conflicts and
review load grew faster than throughput.

**Some decisions are yours.** Whether to keep a native quirk, which licence to ship, whether a dead UI feature is
removed or exposed (the rubber-band zoom got a toolbar button): the agents raised these, and I made the decisions.

**Read the estimate correctly.** The 8 to 11 months in my plan assumed a human writing the code. AI did not remove the
work: it moved it from typing to specifying, reviewing and verifying. The speed came from mature open-source sources to
port from, an existing test contract and an oracle for every phase. Without those three, expect far less.

## Conclusion

Converting a C++ solution to cross-platform C# with AI is less about translation than about engineering a process. The
AI needs a contract to satisfy, a source it is allowed to port, oracles it cannot argue with, and a written plan whose
exit criteria are checked by someone other than the author. With those in place, a parallel team of agents can do in
days what I planned for months, and you can trust the result because the tests say so.

The library now ships as a pure managed package for .NET Framework 3.5 through .NET 10 on Windows (`net35` was added
after the port), plus a `net10.0` GTK
package for Linux and macOS. It has no native code, no run-time extraction and no bitness-specific wrappers, and form
filling has been added on top. Hardening continues: more corpus files, more fuzzing and profiling.
