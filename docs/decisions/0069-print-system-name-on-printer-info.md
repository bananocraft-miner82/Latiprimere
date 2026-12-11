# 0069: Which print system a printer belongs to

- Status: Accepted
- Date: 2026-12-02

## Context

The demo app's Printers page ([ADR 0068](0068-demo-app.md), DA-2) lists printers grouped by print system, as the approved layout shows. The public API can't support that:
- **`PrinterInfo` doesn't say** which print system a printer is from: it has its ID, name, description, location, make and model, state and whether it's the default.
- **Its ID is opaque:** "Treat it as opaque: store it and pass it to `PrinterCatalog.GetPrinterAsync` later, even after a restart, but don't parse it." The prefixes it happens to have today, `cups:`, `windows:` and `ipp:`, are the print systems' own business, and a demo mustn't teach reading them.
- **The catalog knows:** it asks each print system for its printers, and already gives each printer it wraps its print system's name, for the spans and metrics of [ADR 0065](0065-tracing-and-metrics.md). It names skipped print systems the same way, in `SkippedPrintSystem.PrintSystemName`.

Any application showing printers from several print systems wants this: a list grouped by source, or "Office Laser (Windows)" beside "Office Laser (IPP)" when the same printer is reached both ways. And an application told that CUPS was skipped can't today say which of its printers that leaves out.

Owner, 2026-12-02, choosing between this, a flat list, and parsing the IDs: "Use recommendations", that is, add it to the library first, with an ADR of its own.

What the print systems call themselves (`IPrintSystem.Name`): `CUPS`, `Windows` and `IPP`. `IPrintSystem.Name`'s documentation says it is "used in diagnostics"; `SkippedPrintSystem.PrintSystemName`'s gives "Windows spooler" as an example, which no print system is called.

## Decision

Owner, 2026-12-02: "Accept ADR 0069": D1 to D4 as recommended.

**D1. A property on `PrinterInfo`.** Recommended: `string? PrintSystemName { get; init; }`, the name of the print system the printer belongs to, as `IPrintSystem.Name` gives it; `null` when the printer didn't come from the catalog, such as one a print system made itself, or one an application's own `IPrinter` class describes.
- **On `PrinterInfo`, not `IPrinter`,** so a listing has it for every printer without looking each one up.
- **A string, not an enum:** an application or a later package can bring its own print system, and the name is what `SkippedPrintSystem` already gives.
- **Nullable,** as nothing outside the catalog sets it, and a record's new property needs a default that keeps today's behaviour (CONTRIBUTING.md, "Changing the Public API").
- *Alternatives:* `IPrinter.PrintSystemName`, a member with a default implementation, which a listing doesn't have; or a print system object, which would put print systems in the public API.

**D2. The catalog sets it, always.** Recommended: every `PrinterInfo` the catalog gives has it: those in `GetPrintersAsync` and `GetPrinterListingAsync`, and the `Info` of the printers from `GetPrinterAsync` and `GetDefaultPrinterAsync`. The catalog sets it with `with`, over whatever the print system gave, so a print system can't claim to be another. The print systems themselves leave it `null`.

**D3. Its values are `IPrintSystem.Name`'s,** the same strings as `SkippedPrintSystem.PrintSystemName` and the `latiprimere.print_system` tag of the spans and metrics, so an application can match its printers to a skipped print system, and to its telemetry. They become text people see, so:
- `IPrintSystem.Name`'s documentation says it is shown to people, in listings and when a print system is skipped, and should be short;
- `SkippedPrintSystem.PrintSystemName`'s example becomes "CUPS" or "Windows", the names in use;
- the three names stay as they are: `CUPS`, `Windows` and `IPP`. Changing them would change the telemetry tag's values, which ADR 0065 made a commitment.

**D4. The ID stays opaque.** `PrinterInfo.Id`'s documentation adds: to know which print system a printer belongs to, read `PrintSystemName`, not the ID.

### Public API (additive)

- `PrinterInfo.PrintSystemName`, `string?`, `init`, default `null`.

### What it touches

- **Abstractions:** the property and its documentation; the documentation of `PrinterInfo.Id`, `IPrintSystem.Name` and `SkippedPrintSystem.PrintSystemName`.
- **The catalog:** sets it in listings, and in `CatalogPrinter.Info`, which already knows its print system's name.
- **Tests:** a listing from two print systems names each printer's; a looked-up and a default printer's info has it; a name a print system set is replaced; a printer not from the catalog has none.
- **Samples:** the CLI's `list` shows each printer's print system; the demo's Printers page groups by it (DA-2).
- **Docs:** "Finding printers" shows it; the changelog; the regenerated API reference.

### What building found

Built 2026-12-02 (owner: "Build it here"), on `feature/demo-app-overview-status-capabilities`, beside the demo's DA-2:
- **`CatalogPrinter.Info` is no longer the print system's own object,** but a copy with the name, made once when the printer is wrapped, as the info doesn't change after the lookup. One test that checked it was the same object now checks it is equal but for the name.
- **The CLI's `list`** gives each printer as `name (ID, state, print system)`; the end-to-end CLI scenario checks it names IPP.
- **"Finding printers" said one sentence twice,** about `GetPrinterListingAsync`; the second is now about matching skipped print systems to printers.

## Consequences

- **An application can group printers by where they come from,** and tell which printers a skipped print system leaves out, without reading IDs.
- **Two `PrinterInfo`s for the same printer, one from its print system and one from the catalog, are no longer equal,** as records compare every property. Only code that holds print systems directly sees both, and the catalog's are the ones applications get.
- **The print systems' names are now shown to people,** so renaming one is a visible change as well as a telemetry one.
