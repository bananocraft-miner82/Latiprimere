# 0085: Shared source in Latiprimere.Common

- Status: Accepted; D3 amended by [ADR 0091](0091-scanning-fax-and-cloud-printing.md) (S5, 2026-12-26): an area may need a package; and on 2026-12-29: a general helper goes in Common from the start
- Date: 2026-12-23

## Context

ADR 0084 added small private helpers that already exist elsewhere, written again in each class that needed them. A survey of `src/` on 2026-12-23 found:

- **Argument checks:**
  - An enum value that the enum doesn't define is refused by hand in 11 places: `PrintOptions.ValidateDefined` (used by eight settings and `Finishings`), `CupsOptions.Encryption`, `WindowsOptions` (2), `ZplLabel.CheckDefined` (a copy of `ValidateDefined`) and `EscPosReceipt` (5).
  - Control characters are refused in `PrintOptions.ValidateJobText`, `ZplLabel` and `EscPosReceipt`, each with its own rules for line breaks.
  - `ThrowIfNotFinite` is written twice, in `Documents/Length.cs` and `Ipp/Documents/PdfDocumentWriter.cs`.
- **Units:**
  - Millimetres per inch is declared 8 times as a constant and 3 times as a local constant, and written inline in `TextDocumentConverter`.
  - Hundredths of a millimetre is declared 3 times.
  - There are 4 `ToPoints` methods and 3 `ToHundredths` methods.
  - The spelling varies: `MillimetersPerInch` and `MillimetresPerInch`.
  - They don't all calculate in the same order: `mm / 25.4 * 72` and `mm * 72 / 25.4` can differ in the last bit. `PrintSpeedRange.ToHundredths` in Abstractions and `IppLabelSettings.ToHundredths` in Ipp must round alike, and A-06 of the ADR 0084 audit was that kind of mismatch.
- **Status comparison:** `StatusPolling.HasChanged`, both overloads, is copied into `WindowsStatusWatch`, because Windows can't see Abstractions' internals. ADR 0084's counts had to be added to both copies.

The repository already shares internal code in two ways:
- **`InternalsVisibleTo`:** `Latiprimere.Ipp` opens its internals to Cups, Windows and Preview, and `Latiprimere.Documents` to the designer.
- **Linked source files:** 47 `<Compile Include="..\X\File.cs" Link="Shared\File.cs" />` items compile one file into several assemblies, as [ADR 0053](0053-document-generation-companion.md) does for the PDF writer:
  - `Latiprimere.Ipp/Connections` (6 files) into AppSocket;
  - `Latiprimere.Ipp/Documents` (30 files) into Documents, and 8 of them into Documents.Commands, with their message resources;
  - `Latiprimere.Documents.Commands` (2 files) into Documents;
  - `PrinterIdRedaction.cs` from Abstractions into `Latiprimere`.

Each of these lives in the project that wrote it first, so nothing says which files are shared, or who else depends on them.

Owner, 2026-12-23, on a proposal to share these helpers as linked files or extension members: "Can we put these into a new project (Latiprimere.Common) and link them from there? At least then it's clear what's meant for that project and what should be contained in it."

## Decision

### D1. A project of shared source, never referenced

- **`src/Latiprimere.Common/Latiprimere.Common.csproj`** holds source that more than one library compiles.
- **It builds on its own,** for both target frameworks, so its code is analyzed and tested once, in `tests/Latiprimere.Common.Tests`. Its assembly is never shipped and never referenced by a library: the libraries compile its files instead.
- **Not a package:**
  - `<IsPackable>false</IsPackable>` is written out in the project file, because `generate-sboms.sh` and `wait-for-packages.sh` skip a project by finding that line;
  - `EnablePackageValidation` is false, as for `Latiprimere.Documents.Generators`.
- **No public API:** the public-API analyzer stays on, with empty `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, so a `public` type in it fails its build. Its types are `internal`, and so they're internal in every assembly that compiles them.
- **Its own dependencies:** it references `Latiprimere.Abstractions`, so code in it may use Abstractions' public types, as the status comparison does. Every library that compiles it references Abstractions already.
- **A guard against referencing it:** a library that adds a `ProjectReference` to `Latiprimere.Common` fails its build. Otherwise its package would depend on a package that doesn't exist.

### D2. Linked by area

- **Areas:** the files are grouped in folders, one area each, such as `Checks/`, `Units/` and `Status/`.
- **Opting in:** a library names the areas it compiles, in one property:

  ```xml
  <LatiprimereCommon>Checks;Units</LatiprimereCommon>
  ```

  `src/Directory.Build.targets` (new) turns each area into `Compile` items, linked as `Common\<area>\...`. Being a `.targets` file, it reads the property after the project has set it.
- **Why areas:** a library compiles only what it uses. That matters once larger code, such as the PDF writer, moves here (D8), as linking everything would put it into AppSocket.
- **Folders left out:** the items never include `Latiprimere.Common`'s own `bin/` or `obj/`, whose generated files would otherwise be compiled into every library.
- **Usings:** the files compile with the libraries' implicit usings, which every library project has turned on.

### D3. What belongs in it

**Belongs here:** code with no dependency beyond .NET and Abstractions' public types, which two or more libraries need, and whose behaviour must be the same in each.

**Doesn't belong here:**
- **Code one library uses:** it stays private to that library. **Amended 2026-12-29** (owner, on ADR 0096's first code: helpers "can be placed in the Common project so they're re-usable, unless there's a very good reason to keep them as private static"): only code about what that library does stays private. A helper that would read the same in any library goes in Common from the start.
- **Code that needs another library's internals,** such as IPP's office settings. It goes in that library, where `InternalsVisibleTo` already shares it. ADR 0084's copies in the IPP and Windows printers are tidied up that way (step CO-5), not in Common.
- **Thin wrappers** that pass a library's own messages to shared code, such as each factory's `ValidateCredentials`.
- **Code that only shares a name,** such as `ToOrientation` and `ToPrintQuality`, which translate each print system's own values.

### D4. Which libraries may link it

**The rule:** a library that sees another library's internals doesn't link Common: it uses that library's copy.

**Why:** a second copy of an internal type it can already see is CS0436, and under `TreatWarningsAsErrors` that's a build error. A wrong link therefore fails at once.

**Today that means:**
- **Linking:** Abstractions, Ipp, Documents, Documents.Commands, AppSocket, Rendering.Pdfium, HealthChecks and `Latiprimere`, each only for the areas it uses.
- **Using Ipp's copy:** Cups, Windows and Preview.
- **Using Documents' copy:** the designer.
- **Not linking:** `Latiprimere.Documents.Generators`, a .NET Standard 2.0 analyzer.

### D5. Messages

**No messages to start with:** Common's first areas carry no message text. Their checks use .NET's own messages, or take the message as an argument, so each library keeps its own message resources.

**When an area needs messages,** as the PDF writer does when it moves (D8), it follows the pattern already used for `PdfMessages.resx` and `ImageMessages.resx`. The `.resx` is linked with a `LogicalName` of its own in each library, and read by a small class in that library.

### D6. Namespaces and form

- **Namespace:** the types are in the `Latiprimere` namespace, so code in every library's own namespaces sees them without a `using`.
- **Argument checks as extension members:** C# 14 lets a static method be added to an existing type, so the checks read like .NET's 189 `ThrowIf…` calls already in the code:

  ```csharp
  ArgumentOutOfRangeException.ThrowIfUndefined(value, nameof(PrintOptions.Quality));
  ```

  This depends on step CO-1. If StyleCop or the public-API analyzer doesn't take C# 14 extension blocks, the checks are a plain internal static `Guard` class instead (`Guard.ThrowIfUndefined(...)`), with the same members.
- **Units as a static class, not extensions:** `Units.MillimetresToPoints(width)`, and a helper that turns a paper size into a page size. Extensions on `double` would show up on every number in each library, and a named class is clearer.
- **Spelling:** members are spelt as the rest of the code spells them today (`Millimetres`), so the code reads the same either side of a link. Public names stay as they are.

### D7. Tests

- **The tests live in `tests/Latiprimere.Common.Tests`,** which reaches the internals through `InternalsVisibleTo` from `Latiprimere.Common`.
- **One behaviour, tested once:** for example that every enum check refuses a value the enum doesn't define and names the setting, and that conversions round as they're sent. The libraries' own tests still check what each setting refuses.
- **Pixel-for-pixel tests:** the tests that check the preview matches the printout are run after the unit conversions are moved, because the order of calculation is part of what they check.

### D8. The files already shared move here, later

The 47 linked files move into Common areas once D1 to D7 are in place, so that every shared file lives in one project:
- `Connections/`, from Ipp;
- `Pdf/` and `Images/`, from Ipp's `Documents`, with their messages;
- `Barcodes/` and `Text/`, from Documents.Commands;
- `PrinterIds/`, from Abstractions.

Their tests stay where they are, in the projects that use them, unless they test only the shared code.

### Work packages

| # | What | Done when |
|---|---|---|
| CO-1 | Spike: one C# 14 extension block through StyleCop 1.3.180, the public-API analyzer 5.6.0 and `latest-recommended` analysis, on both target frameworks | It builds with no warnings, or the `Guard` fallback (D6) is chosen |
| CO-2 | The project, its tests, `src/Directory.Build.targets` with the area linking and the reference guard, the solution entry, and a short README in the project on D3 and D4 | An empty area links into one library and the solution builds; a deliberate wrong link fails with CS0436 |
| CO-3 | `Checks/`: undefined enums, non-finite numbers and control characters (with the message passed in), used everywhere listed in the context | The 11 enum checks and the other copies are gone; the full suite passes |
| CO-4 | `Units/` and `Status/`: the conversions and the status comparison, with `WindowsStatusWatch` using Ipp's copy | One definition of each; the preview-matches-printout tests pass |
| CO-5 | Outside Common, in `Latiprimere.Ipp`: ADR 0084's copies in the IPP and Windows printers (keeping a job's final counts, copying office and label settings into capabilities, the new option flags, finding the PIN setting, the office-settings read with its fallback), each written once and used by both | Each exists once; the IPP and Windows suites pass |
| CO-6 | D8: the 47 linked files move into Common areas | No `Compile Include="..\..."` is left outside Common's linking; the full suite and the end-to-end scenarios pass |

None of these change behaviour or public API. CO-5 doesn't depend on Common and can go first.

## Decisions taken with the owner

All three as recommended (owner, 2026-12-23: "Accept the ADR"):

- **D8, the files already shared:** they move into Common (CO-6), so every shared file lives in one project.
- **D6, extension members:** the argument checks are C# 14 extension members on the exception types if CO-1's spike passes, and a `Guard` class otherwise.
- **CO-5:** ADR 0084's copies in the IPP and Windows printers are tidied in this ADR, written once in `Latiprimere.Ipp`.

## Consequences

- **One home for shared source:** a file in Common is shared by design, and its README says what may go there and which libraries may link it.
- **Same behaviour everywhere:** an enum check, a conversion or a status comparison behaves the same in every library, and is tested once.
- **Each library still carries its own copy** of what it links. That's small for checks and units. It's why areas exist for the larger code in D8, and trimming removes what a library doesn't use.
- **The linking rule is enforced by the compiler:** a library that already sees Ipp's or Documents' internals can't link Common without CS0436 failing its build. A new library that gets `InternalsVisibleTo` from Ipp, say, must take Common out of its own areas.
- **A project that is never shipped** is built and tested like the others. The release scripts skip it, as they do the generator.
- **Stack traces name the type in each assembly,** such as `Latiprimere.Ipp`'s copy of `Units`, rather than one shared assembly.

## What the spike found (CO-1, 2026-12-23)

**Extension members pass, so D6 stands and the `Guard` fallback isn't needed.**

**How it was checked:** a throwaway project in the scratchpad, built with the repository's own settings: `src/Directory.Build.props`, `.editorconfig`, `nuget.config` and `global.json` (SDK 11.0.101). So StyleCop 1.3.180, the public-API analyzer 5.6.0, `latest-recommended` analysis, `TreatWarningsAsErrors` and `IsAotCompatible` all applied. A shared file with two extension blocks was linked into a library with a public type that calls it:
- `extension(ArgumentOutOfRangeException)`, with `ThrowIfUndefined<TEnum>`, `ThrowIfNotFinite` and a private helper;
- `extension<TEnum>(TEnum value)`, with an instance property.

**What passed:**
- **Both target frameworks** build with no warnings.
- **Run time:** the exception, `ParamName`, `ActualValue` and .NET's message are the same as `PrintOptions.ValidateDefined` gives today, on net10.0, on net11.0, and published with Native AOT (net11.0, win-x64) with no trimming or AOT warnings.
- **D1's guard:** a `public` type or extension block in the shared file fails with RS0016, one entry for the type, the block and each member.

**What CO-2 and CO-3 must allow for:**
- **Style:** the repository's block-body rules (IDE0025, IDE0027) apply inside extension blocks too.
- **Docs:** SA1600 requires XML docs on each member of an extension block, but not on the block itself. Common documents the blocks anyway.
- **Names:** an extension's name mustn't match any member of the type it extends, static ones included. An instance property `IsDefined` on enums failed with CS0428, because lookup found the static `Enum.IsDefined` first.
- **Parameter names:** `[CallerArgumentExpression]` gives `value` inside an `init` accessor, so settings pass their own name, `nameof(PrintOptions.Quality)`, as they do today. The default name helps only method parameters.
- **Stack traces:** with a private throw helper, the top frame is the helper. CO-3 throws in each check instead, so the top frame names the check, as `ValidateDefined` does today.

**D4 needs a guard (CO-2):** a second copy in a library that already sees Ipp's or Documents' internals doesn't always fail:

| The library's code | Result |
|---|---|
| Names a shared type | CS0436, an error |
| Calls a shared extension member | CS0121, an ambiguous call, an error |
| Uses neither | Builds, with an unused second copy |

So D4's "a wrong link fails at once" holds only once the copy is used. CO-2 makes it hold always:
- Each area has an internal marker type.
- The linking targets add a generated file that names the marker of every area a library links.
- A library that also sees another assembly's copy then fails with CS0436 as soon as it links.

**No project today sees two copies.** No project sees the internals of two libraries that would link Common:
- Cups, Windows and Preview see only Ipp's;
- the designer sees only Documents';
- the test projects that see two assemblies' internals, such as `Latiprimere.Cups.Tests` (Cups and Ipp), see only one that links Common.

## What building found (CO-2, 2026-12-23)

**Built:**
- `src/Latiprimere.Common`, with its README on D3 and D4, and `tests/Latiprimere.Common.Tests`, both in the solution.
- `src/Directory.Build.targets`, which links the areas a library names in `LatiprimereCommon`, shown under `Common\`.
- The first area, `Checks`, with `ArgumentOutOfRangeException.ThrowIfUndefined`, linked into `Latiprimere.Abstractions`. `PrintOptions` uses it in place of its private `ValidateDefined`, as the proof that a linked area works; the rest of the checks are CO-3's.
- CONTRIBUTING's project rules and test table name the project.

**One marker, not one per area:** CO-1 proposed a marker type in each area. One is enough, and stricter. `LatiprimereCommon.cs` is linked with any area, and names itself, so a library that sees another assembly's copy fails with CS0436 whichever areas each links. That is D4's rule: such a library links none.

**MSBuild details the targets handle:**
- **Wildcards:** a wildcard made by an item transform (`@(Area->'...\%(Identity)\**\*.cs')`) isn't expanded, and reached the compiler as a file named `**\*.cs`. The wildcards are written into a property instead, which `Include` expands.
- **Escaping:** a property function's result comes back escaped, so `Checks;Units` was one item named `Checks;Units`. Both properties are unescaped with `[MSBuild]::Unescape`.
- **Spelling:** spaces, empty names and a trailing `;` are dropped, so `" Checks;;Units; "` names two areas. An empty name would otherwise have linked the whole project, `obj` included; `bin` and `obj` are excluded besides.

**Checks, each made on purpose and then undone:**

| Change | Result |
|---|---|
| Abstractions names an area `Missing` | The build fails before compiling: "Latiprimere.Abstractions names Missing in LatiprimereCommon, but Latiprimere.Common has no such area." |
| Ipp and Windows both link `Checks` | Ipp builds; Windows fails with CS0436 on `LatiprimereCommon`, which it also sees in Ipp |
| HealthChecks references `Latiprimere.Common` | The build fails: "Latiprimere.HealthChecks references Latiprimere.Common, which isn't a package." |

**Tests:** Common's 9 tests pass on net10.0 and net11.0. They check that the assembly has no public type, that every defined value is kept, and that a value its enum doesn't define is refused with its name and value. One pins down that a combination of a `[Flags]` enum's values is refused unless the enum names it, as `Enum.IsDefined` does, so a flags enum needs a check of its own. Abstractions' enum option tests pass unchanged.

## What building found (CO-3, 2026-12-23)

**The `Checks` area now holds three checks,** each tested in `tests/Latiprimere.Common.Tests` (35 tests, on net10.0 and net11.0):
- `ArgumentOutOfRangeException.ThrowIfUndefined`, from CO-2;
- `ArgumentOutOfRangeException.ThrowIfNotFinite`;
- `ArgumentException.ThrowIfControlCharacter(text, message, allowLineFeeds)`, which makes its message from the character it refuses, and only then.

**Linked by:** Abstractions, Ipp, Documents and Documents.Commands. Cups, Windows and Preview use Ipp's copy, and the designer uses Documents'. The solution builds with no warnings, so no library holds a second copy.

**Replaced:**

| Where | What was there |
|---|---|
| `CupsOptions.Encryption`, `WindowsOptions` (2) | Hand-written enum checks |
| `EscPosReceipt` (5), `ZplLabel` (2) | Hand-written enum checks, and ZPL's private `CheckDefined` |
| `EscPosReceipt` (4), `ZplLabel` (2) | Control-character loops, and the private `RefuseControlCharacters` and `CheckNoControlCharacters` |
| `PrintOptions.ValidateJobText` | `value.Any(char.IsControl)` |
| `PdfDocumentWriter` (6), `PdfSyntax.FormatNumber` | The private `ThrowIfNotFinite` and an inline check |

ZPL and ESC/POS share one message for a control character, `CodePages.ControlCharacterMessage`. Every exception keeps its type, parameter name and message, so no test changed, and nothing a package user sees has changed.

**Left as they are,** as D3 has it:
- `Length`'s own `ThrowIfNotFinite`: it has a message of its own, and making that message on every length, before knowing it's needed, would cost the layout of every page. It returns the number, for use inside an expression.
- `DocumentValidator.Defined`, which throws a different exception with its own message, and `DocumentModelProperty`, which checks the enum together with another condition.
- The checks that test a number is finite and in range in one condition, such as `TextStyle.Size`, and the code that decides what to draw rather than what to refuse, such as `TextShaper`.

## What building found (CO-4, 2026-12-23)

**Two new areas,** tested in `tests/Latiprimere.Common.Tests`:
- `Units`: the constants, millimetres per inch and centimetres per inch, points per inch, and hundredths of a millimetre per millimetre and per inch, with conversions between millimetres, points, dots and IPP's hundredths.
- `Status`: `StatusChanges.HasChanged`, for a job's status and for a printer's.

**Linked by:**
- Abstractions and Ipp: Checks, Status and Units. Ipp links Status for Windows, which uses Ipp's copy, though Ipp itself doesn't call it.
- Documents and Documents.Commands: Checks and Units.

**Replaced:**

| Where | What was there |
|---|---|
| `StatusPolling` (2), `WindowsStatusWatch` (2) | Two copies of both comparisons |
| Ipp's image and text layout, test page, printer margins, raster encoder, raster planner, PWG and PCLm writers; the preview; Windows' GDI printing; ZPL; `Length` | Eight constants for millimetres per inch, three local ones, `72 / 25.4` twice and inline twice, four `ToPoints` methods |
| `PrintSpeedRange`, `IppLabelSettings`, `IppPrintableAreaMapper`, `IppJobTemplateMapper` | Three `ToHundredths` methods and three constants for hundredths per millimetre |
| The raster encoder and the PWG writer | Two constants for hundredths per inch |
| `JpegReader`, `ExifReader`, `IppCapabilitiesMapper`, `RasterJobPlanner` | Four spellings of centimetres per inch |

`PageSize.PointsPerInch`, which is public, is now `Units.PointsPerInch`, with the same value. The comparison tests moved from `StatusPollingTests` and `WindowsStatusWatchTests` to Common's.

**Which formula:** millimetres became points three ways, which disagree in the last digit for about a third of lengths:
- `mm / 25.4 * 72`, in the raster encoder and the preview;
- `mm * 72 / 25.4`, in the image and text layout and the test page;
- `mm * (72 / 25.4)`, in `Length` and the printer margins.

`Units` uses the first. The raster encoder and the preview keep their numbers, so a preview still matches its printout. It is also the most exact for inch-based paper: of the 473 sizes from 1 to 60 inches in eighths, it gives 70 a point inexactly, against 93 and 134 for the others, and gives Letter's width as exactly 612 points where the others give 612.0000000000001.

**What it costs:** no formula is best both ways. A length made from millimetres and read back in millimetres, through `Length.FromMillimeters` and `Millimeters`, comes back exactly less often: of the lengths from 0 to 500 mm in tenths, 1,099 of 5,001 miss by the last digit, against 856 with `Length`'s old `mm * (72 / 25.4)` and its inverse. For example, 0.5 mm reads back as 0.49999999999999994. The shared formula was kept, as a document's lengths should come out as its printout and preview do, and a length should be compared with a tolerance, or rounded, as the designer does before showing one.

Dots, and hundredths of a millimetre, were already converted one way everywhere, so those results are unchanged.

**What moved by the last digit:**
- `Length` and Ipp's image and text layout, test page and printer margins now give the shared formula's result.
- The starter templates kept in `samples/Latiprimere.Examples/Templates` were made again with `save-starters`, with the owner's agreement (2026-12-23: "Regenerate them"). Five numbers in their JSON changed, each in its last digit, such as a 4 mm spacing from 11.338582677165356 to 11.338582677165354 points. Their pictures, sample data and model descriptions came out the same, byte for byte.
- The changelog says so, as `Length` is in a package.

**Left as they are:**
- `PwgMediaNameParser`'s millimetres per inch, a `decimal`, so that sizes parsed from media names stay exact.
- `PngReader`'s metres per inch and `WindowsCapabilitiesMapper`'s tenths of a millimetre, each used once.
- The designer's pixels per point, which is the screen's.

## What building found (CO-5, 2026-12-23)

ADR 0084's copies in the IPP and Windows printers each exist once, in `Latiprimere.Ipp`, which Windows sees the internals of:

| What | Written once as | Was |
|---|---|---|
| Keeping a job's final counts | `KeptJobRead`, with `Run`, `Status`, `Keep` and `StartNewRun` | The same 45 lines in `IppPrintJob` and `WindowsPrintJob` |
| Copying office and label settings into capabilities | `IppOfficeSettings.CopyTo`, which gives none of them for a Windows queue without an IPP printer | Eight lines in each printer's `GetCapabilitiesAsync` |
| The new option flags | `IppOfficeSettings.AppliedOptions`, the nine flags of ADR 0084 | Nine lines in each printer's `AppliedOptions` |
| Finding the PIN setting | `IppOfficeSettings.FindPinSetting` | The same three lines in each printer's submission |
| The office read with its fallback | `IppPrinter.TryReadOfficeSettingsAsync`, which gives `null` where the printer can't be asked; each printer then names its own fallback | A `try`/`catch` in `IppPrinter`, and a private method in `WindowsPrinter` |

**What stays apart:**
- The fallbacks themselves. `IppPrinter` falls back to its typed attributes and the vendor options' answer. `WindowsPrinter` falls back to what its route's query found.
- The rest of each printer's option flags: Windows doesn't apply finishings or an output bin.

Nothing a caller sees has changed, and no test changed: the IPP and Windows suites, which cover each piece, pass as before.

## What building found (CO-6, 2026-12-23)

**The 47 links were 39 files,** some linked into two libraries. They moved into six areas, with the three message files and their readers. No `Compile Include="..\..."` is left outside Common's linking:

| Area | Files | From | Linked by |
|---|---|---|---|
| `Connections` | 6 | Ipp's `Connections` | Ipp, AppSocket |
| `Images` | 8, with `ImageMessages` | Ipp's `Documents` | Ipp, Documents, Documents.Commands |
| `Pdf` | 22, with `PdfMessages` | Ipp's `Documents` | Ipp, Documents |
| `Barcodes` | 1, with `BarcodeMessages` | Documents.Commands | Documents, Documents.Commands |
| `Text` | 1 | Documents.Commands | Documents, Documents.Commands |
| `PrinterIds` | 1 | Abstractions | Abstractions, Latiprimere |

**How the areas were drawn:** each library compiles exactly the files it did before, checked file by file against the last commit. Documents.Commands reads PNGs but writes no PDF, so the JPEG reader, the PNG decoder and the image orientation, which only the PDF writer uses, are in `Pdf`, not `Images`. `Pdf` needs `Images`; the README says so.

**Namespaces:** the files took the `Latiprimere` namespace (D6), from `Latiprimere.Ipp.Documents`, `Latiprimere.Ipp.Connections` and Documents.Commands' own. None of the 39 types shares a name with any other type in the repository, so none can capture another's references. 37 `using` lines that named the old namespaces went, as did two names written out in full.

**Messages:**
- An area's `.resx` is embedded by `src/Directory.Build.targets` under the name Common gives it, such as `Latiprimere.Common.Pdf.PdfMessages`, in every library that links the area.
- Each is read by a class beside it, written by hand: Documents' three readers moved into the areas for this. Ipp's two generated readers and Documents.Commands' generated `BarcodeMessages` went with their `.resx` files, as the source generator can't name a class for a file outside the project.
- Building Common itself, the SDK named each `.resx` after the class beside it, `Latiprimere.PdfMessages`, so its tests couldn't read them. Common's project now names them as the libraries do. A new test, `MessageReadersTests`, checks that every message in each file has a member in its reader and that every member finds its message; it failed before this was fixed.
- The wildcard for the `.resx` files came back escaped from a property function, as in CO-2, and is unescaped.
- A review found that the names were made by turning `\` into `.`, but a path on Linux and macOS has `/`, so a package packed there, as release packages are, would have named a file `Latiprimere.Common.Pdf/PdfMessages`, and every message from it would have thrown `MissingManifestResourceException`. Both names, the libraries' and Common's own, now turn either separator into `.`. Built and packed on Linux in the .NET 11.0.101 SDK container (2026-12-23), the Ipp, Documents and Documents.Commands packages embed every file under its dotted name, for both frameworks, and Common's tests, `MessageReadersTests` with them, pass there.

**Removed, with the owner's agreement** (2026-12-23: "Delete them"): Documents.Commands' own `Resources/ImageMessages.cs`, a reader nothing used once Common's replaced it, and the empty `Barcodes` folder it left.

## Three more checks (2026-12-23)

At the owner's request, the PDF writer's own checks moved into `Checks`, so other code can use them as it needs them:
- `ArgumentOutOfRangeException.ThrowIfNotPositive`: more than 0 and finite, as a size must be.
- `ArgumentOutOfRangeException.ThrowIfNotComponent`: from 0 to 1, as a colour's component must be.
- `ArgumentOutOfRangeException.ThrowIfAnyNotFinite`: several numbers, naming the first that isn't finite. It throws itself, rather than through `ThrowIfNotFinite`, so the top frame of a stack trace names it.

Each throws what the writer's private copy threw: the same exception, parameter name and value. `HorizontalStackBuilder.RelativeItem` and `TableColumnsBuilder.Relative` in Documents had the positive check written out, with the same exception, and use it now. Checks with another limit too, such as `TextStyle`'s largest size, are left as they are.
