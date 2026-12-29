# Latiprimere.Common

Source that more than one library compiles into itself ([ADR 0085](../../docs/decisions/0085-shared-source-in-latiprimere-common.md)).
It builds and is tested on its own, in `tests/Latiprimere.Common.Tests`, but it isn't a package, and no library
references it. Its types are `internal`, so they're internal in every library that compiles them.

## Linking an area

The source is grouped in folders, one area each. A library names the areas it compiles:

```xml
<PropertyGroup>
	<LatiprimereCommon>Checks;Units</LatiprimereCommon>
</PropertyGroup>
```

`src/Directory.Build.targets` then compiles each area's files into it, shown under `Common\`, with
`LatiprimereCommon.cs`, which marks the library as one that links Common. The build fails if an area named doesn't
exist, or if a library adds a `ProjectReference` to this project.

| Area | What it holds | Linked by |
|---|---|---|
| `Barcodes` | `BarcodeData`, the checks of a barcode's data, with their messages | Documents, Documents.Commands |
| `Catalogs` | `CatalogFailures`: which failures of a print or scan system a catalog goes on without, and how a failure is traced | Latiprimere, Scanning |
| `Checks` | Argument checks, as extension members on .NET's exception types: `ThrowIfUndefined`, `ThrowIfNotFinite`, `ThrowIfAnyNotFinite`, `ThrowIfNotPositive`, `ThrowIfNotComponent` and `ThrowIfControlCharacter` | Abstractions, Ipp (and so Cups, Windows and Preview), Documents (and so the designer), Documents.Commands, Scanning |
| `Connections` | Opening a TCP connection, IPv6 and IPv4 together, to an address a printer can have | Ipp (and so Cups and Windows), AppSocket, Scanning.Escl |
| `Discovery` | Browsing for devices announced over multicast DNS, asking from its port and from ports of our own ([ADR 0093](../../docs/decisions/0093-searching-without-multicast-replies.md)), reading what they announce, and making a URI of an address they may have. Needs `Connections`, and the package Tmds.MDns, which a library that links it references itself | Ipp (and so Windows), Scanning.Escl |
| `Files` | `PrivateFiles`: folders and files only the current user can use, for jobs kept on disk | Outbox, Ipp (for CloudPrinting.Server) |
| `Http` | HTTP connections to devices: the handler, the stall guard, certificates trusted by fingerprint and Basic authentication, with their messages. Needs `Connections` | Ipp (and so Cups and Windows), Scanning.Escl |
| `Images` | Reading PNG and EXIF, with their messages | Ipp, Documents, Documents.Commands, Scanning |
| `Jobs` | `DocumentListChecks`, the checks of a job's documents every print system makes, with their messages | Abstractions, Latiprimere |
| `Pdf` | The PDF writer and what it embeds: JPEGs, decoded PNGs and the standard fonts, with its messages. Needs `Checks`, `Images` and `Units` | Ipp (and so Cups, Windows and Preview), Documents, Scanning |
| `PrinterIds` | `PrinterIdRedaction`, leaving credentials out of printer and scanner IDs | Abstractions, Latiprimere, Scanning |
| `Status` | `StatusChanges.HasChanged`, whether a job's or printer's status has changed enough to report | Abstractions, Ipp (and so Windows) |
| `Text` | `CharacterNames`, naming a character in a message | Documents, Documents.Commands |
| `Units` | `Units`: millimetres, points, dots and IPP's hundredths, converted one way everywhere | Abstractions, Ipp (and so Cups, Windows and Preview), Documents, Documents.Commands, Scanning |

An area's `.resx` files are embedded too, under the name Common gives them itself, such as
`Latiprimere.Common.Pdf.PdfMessages`, and read by a class beside them written by hand, as the source generator can't
name a class for a file outside the project.

## What belongs here

Code that two or more libraries need, that must behave the same in each, and that depends only on .NET and on
`Latiprimere.Abstractions`' public types. An area may need a package too, as `Discovery` does; its row in the table
says so, and only the libraries that link it carry the package. `Discovery` and `Http` are here for scanning as well as
printing ([ADR 0091](../../docs/decisions/0091-scanning-fax-and-cloud-printing.md), S5).

Not here:

- **Code one library uses:** it stays private to that library.
- **Code that needs another library's internals,** such as IPP's office settings: it goes in that library, which
  shares it through `InternalsVisibleTo`.
- **Thin wrappers** that pass a library's own messages to shared code, such as each factory's `ValidateCredentials`.
- **Code that only shares a name,** such as each print system's `ToOrientation`.
- **A library's own messages:** a check takes its message as an argument, or uses .NET's own. Only code whose messages
  are its own, such as the PDF writer's, brings a `.resx` with it.
- **Public types:** the public-API analyzer fails the build of one.

## Which libraries may link it

A library that sees another library's internals doesn't link Common: it uses that library's copy. Cups, Windows,
Preview, CloudPrinting.Server and CloudPrinting.Proxy use `Latiprimere.Ipp`'s, and the designer uses
`Latiprimere.Documents`'. If one of them linked an area, it would hold a second copy of `LatiprimereCommon`, and its
build would fail with CS0436.

## Writing a shared file

- Put its types in the `Latiprimere` namespace, so each library's code sees them without a `using`.
- Give an extension member a name that no member of the type it extends has, static ones included: an instance
  property `IsDefined` on enums loses to the static `Enum.IsDefined`.
- Throw in each check, rather than in a shared helper, so the top frame of a stack trace names the check.
- If it needs messages, add a `.resx` to its area and a class beside it that reads them, with a member for each:
  `MessageReadersTests` checks both.
- Test it here, in `tests/Latiprimere.Common.Tests`. The libraries' own tests still check what each of their settings
  refuses.
