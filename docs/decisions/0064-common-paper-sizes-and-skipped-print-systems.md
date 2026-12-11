# 0064: Common paper sizes, and the print systems a listing skipped

- Status: Accepted
- Date: 2026-12-01

## Context

Two small items from the plan's tier 3 (plan.md, items 11 and 12), brought forward because they shape the public API, which 1.0 fixes. Each can be added after 1.0 without breaking anything ([ADR 0044](0044-room-to-grow-after-1-0.md)); before it, the shape is free.

**Common paper sizes (item 11).** [ADR 0025](0025-choose-paper-colour-and-tray.md) left them for later: a caller who knows the paper but hasn't read the capabilities has to build a `MediaSize` with its PWG name and dimensions. The docs and samples look A4 up by its name instead:

```csharp
MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "iso_a4_210x297mm");
```

What exists:
- **Every print system matches a chosen size by its PWG name** (`MediaSize.Name`): Windows finds the driver's paper by name (`WindowsCapabilitiesMapper.FindPaperId`), and IPP and CUPS send the name as `media`. So a size built in, with the standard name, is chosen on every print system, whatever the driver calls it.
- **A parser for PWG self-describing names** is in `Latiprimere.Ipp` (`PwgMediaNames`, internal): it reads `iso_a4_210x297mm` into a `MediaSize`, with a display name such as "A4", and refuses names that give no size, or limits such as `custom_min_…`. Windows uses it for its A4 and Letter, the papers images go on by default.
- **`MediaSize` compares by record equality,** which includes `DisplayName`. Its documentation already says to compare by `Name`, as drivers name sizes differently.

**The print systems a listing skipped (item 12).** [ADR 0008](0008-print-system-failure-isolation.md) skips a print system that fails while listing printers, and logs it; the call fails only when every print system fails. It left option (c), a result carrying the failures, for later. Without it, an application can't tell "no printers" from "the CUPS server is down", short of reading its logs: a status page or a printer picker can't say why a printer is missing.

What exists:
- `PrinterCatalog` already collects each failure, with its print system, as a `PrintException`, since the audit's fix wraps other exceptions too.
- `IPrinterCatalog` has three members, and applications implement it, as the samples' tests do with `FakePrinterCatalog`. A new member needs a default implementation.
- `IPrintSystem.Name` names each print system, such as "Windows spooler" or "CUPS".

## Decision

Owner, 2026-12-01: "Accept all", each decision as recommended.

### Common paper sizes

**D1. Which sizes.** Recommended: thirteen, the sizes office, home and photo printers list most often:

| Member | PWG name | Display name |
|---|---|---|
| `MediaSize.A3` | `iso_a3_297x420mm` | A3 |
| `MediaSize.A4` | `iso_a4_210x297mm` | A4 |
| `MediaSize.A5` | `iso_a5_148x210mm` | A5 |
| `MediaSize.A6` | `iso_a6_105x148mm` | A6 |
| `MediaSize.Letter` | `na_letter_8.5x11in` | Letter |
| `MediaSize.Legal` | `na_legal_8.5x14in` | Legal |
| `MediaSize.Tabloid` | `na_ledger_11x17in` | Tabloid |
| `MediaSize.Executive` | `na_executive_7.25x10.5in` | Executive |
| `MediaSize.EnvelopeDL` | `iso_dl_110x220mm` | DL envelope |
| `MediaSize.EnvelopeC5` | `iso_c5_162x229mm` | C5 envelope |
| `MediaSize.Envelope10` | `na_number-10_4.125x9.5in` | #10 envelope |
| `MediaSize.Photo4x6` | `na_index-4x6_4x6in` | 4 × 6 in |
| `MediaSize.Photo5x7` | `na_5x7_5x7in` | 5 × 7 in |

- **Tabloid, not Ledger:** PWG names the 11 × 17 inch size `na_ledger`, but in portrait, as `MediaSize` is, it is sold as Tabloid; Ledger is the same sheet in landscape. The PWG name stays, so printers match it.
- **No B5:** ISO B5 (176 × 250 mm) and JIS B5 (182 × 257 mm) are both called "B5", and a member named for one would surprise users of the other. `FromPwgName` gives either.
- **More can be added later** without breaking anything, as static members.
- *Alternatives:* only A4 and Letter, the two most needed; or every PWG 5101.1 size, about 200, most of which no printer lists.

**D2. Their form.** Recommended: static read-only properties on `MediaSize`, each returning the same instance, as `Encoding.UTF8` does. A `MediaSize` is an immutable record, so sharing one is safe. Their display names are fixed, as in the table, rather than derived from the PWG name, which would give "Ledger", "Number 10" and "Index 4x6".
- *Alternative:* a separate static class, `MediaSizes.A4`, which keeps `MediaSize` small but is one more name to find.

**D3. A size from a PWG name.** Recommended: `MediaSize.FromPwgName(string name)`, returning the size, or `null` if the name isn't the self-describing name of one size: not of the form class, size name, dimensions; dimensions no paper has; or a limit such as `custom_min_25.4x25.4mm`. It throws `ArgumentNullException` for `null`. The display name is derived from the name, as for sizes printers list ("A4", "B5 (JIS)", "100 × 150 mm" for a custom size), and a built-in size's name gives the built-in member, with its display name.
- **The parser moves to `Latiprimere.Abstractions`,** as an internal class there, and `PwgMediaNames` in `Latiprimere.Ipp` calls `FromPwgName`, keeping only what is IPP's own: the custom and roll limits. One parser, so a name gives the same size whether a printer listed it or the application asked for it.
- **Returning `null`, not throwing:** the names Latiprimere reads come from printers, so a name that isn't a size is ordinary, not exceptional, and CONTRIBUTING.md prefers a return value to an `out` parameter. Nullable annotations make the caller handle it.
- *Alternatives:* `TryFromPwgName(string, out MediaSize?)`, the usual .NET pattern, which CONTRIBUTING.md discourages; or a `FromPwgName` that throws `ArgumentException`, convenient for names typed into code but not for names read from printers.

**D4. Comparing sizes.** Recommended: no change. Record equality stays as it is, comparing `DisplayName` too, so `MediaSize.A4 == capabilities.MediaSizes[i]` is `false` when a driver calls it "A4 210 x 297 mm". The guides compare by `Name`, as now: `size.Name == MediaSize.A4.Name`. Choosing a size needs no comparison at all, as print systems match by name.
- *Alternative:* a `MediaSize.IsSameSize(other)` method, or record equality on `Name` alone. The second changes what `==` means for a public record, which surprises; the first can be added later if users ask.

### The print systems a listing skipped

**D5. The shape.** Recommended: a new catalog member returning the printers with the failures:

```csharp
public interface IPrinterCatalog
{
	// As now
	Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default);

	// New, with a default implementation
	Task<PrinterListing> GetPrinterListingAsync(CancellationToken cancellationToken = default);
}

public sealed record PrinterListing
{
	public required IReadOnlyList<PrinterInfo> Printers { get; init; }
	public IReadOnlyList<SkippedPrintSystem> SkippedPrintSystems { get; init; } = [];
}

public sealed record SkippedPrintSystem
{
	public required string PrintSystemName { get; init; }   // IPrintSystem.Name
	public required PrintException Exception { get; init; } // Why
}
```

- **`GetPrintersAsync` stays,** unchanged, for the many callers who only want the printers. `PrinterCatalog` builds both on one internal listing.
- **The default implementation** calls `GetPrintersAsync` and reports nothing skipped, so catalogs of the application's own keep compiling, and say nothing they don't know.
- *Alternatives:* changing `GetPrintersAsync` to return `PrinterListing`, which breaks every caller of the preview packages; or a property holding the last listing's failures, which races between threads, and the catalog is a singleton used from several at once.

**D6. When every print system fails.** Recommended: `GetPrinterListingAsync` doesn't throw; it returns no printers and every failure, as the caller asked for them. It still throws `PrintSystemUnavailableException` when no print system is supported on the platform, as that is a setup error, not a failure of a print system. `GetPrintersAsync` keeps throwing, as ADR 0008 decided.
- *Alternative:* throw, as `GetPrintersAsync` does. Simpler to explain, but a status page would then need both the result and a `catch` to show the same thing.

**D7. Finding the default printer.** Recommended: unchanged, and not part of this ADR. `GetDefaultPrinterAsync` gives a printer, not a list, and a default from a print system that failed is rarely what a caller needs explained. The same pattern can add it later, with a default implementation.

### Docs, samples and tests

- **Docs:** the capabilities and options guides use `MediaSize.A4`; the errors and troubleshooting guide shows `GetPrinterListingAsync` for a status page; the changelog; the regenerated API reference.
- **Samples:** the CLI sample's `list` says which print systems were skipped and why; the examples use the built-in sizes.
- **Tests:** each built-in size's name parses to its own dimensions; `FromPwgName` for standard, custom and JIS names, limits and names that aren't sizes; the IPP mapping's existing tests unchanged, as they now go through the moved parser; the listing with none, some and every print system failing, and with none supported; the default implementation. A harness scenario lists printers with an unreachable CUPS server configured beside the scripted IPP printer.

## Consequences

- **New public API,** in `PublicAPI.Unshipped.txt`: the thirteen `MediaSize` members and `FromPwgName`; `IPrinterCatalog.GetPrinterListingAsync`, `PrinterListing` and `SkippedPrintSystem`. Each is additive, and nothing is renamed or removed.
- **Choosing common paper needs no capabilities read,** and no PWG name typed into code.
- **An application can show why printers are missing,** such as "CUPS: the server at localhost:631 didn't answer", without reading its logs.
- **`Latiprimere.Abstractions` holds the PWG name parser,** which it needs no dependency for: the parsing uses only regular expressions and decimal arithmetic.
- **Size:** about two days for both, with docs and tests.
