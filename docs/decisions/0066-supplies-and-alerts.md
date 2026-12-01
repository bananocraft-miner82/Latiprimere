# 0066: Supplies and alerts

- Status: Accepted
- Date: 2026-12-01

## Context

The plan's tier 1, item 4: "ink, toner and paper levels, and the printer's alerts, on `PrinterStatus`. From IPP's `marker-*` attributes; what Windows drivers report is to be examined. For back-office and kiosk monitoring". It is the last tier 1 item not yet built.

What exists:
- **`PrinterStatus`** ([ADR 0049](0049-following-printers-and-jobs.md)) gives the state, the printer's message, its reasons as IPP `printer-state-reasons` keywords, and whether it takes jobs. It is read by `IPrinter.GetStatusAsync`, and given again by `WatchStatusAsync` whenever the state, message, reasons or accepting flag change. Nothing about supplies.
- **Alerts are already there, as reasons:** `toner-low-warning`, `marker-supply-low-warning`, `media-empty-error`, `door-open-error` and the rest, with `-error`, `-warning` or `-report` saying how serious each is. IPP and CUPS give the printer's own; Windows gives the reasons matching the spooler's status flags, `toner-low-warning` and `toner-empty-error` among them.
- **`PrinterDetails.SuppliesWebPage`** ([ADR 0059](0059-identify-test-page-and-printer-details.md)) points to the printer's own page about its supplies, `printer-supply-info-uri`, but not the levels.
- **The health check** ([ADR 0065](0065-tracing-and-metrics.md)) puts the status in its result's data, and judges the printer by its state and whether it takes jobs.

What printers report over IPP:
- **`printer-supply` and `printer-supply-description`** (PWG 5100.13): one entry for each supply, as `key=value;` pairs taken from the Printer MIB, such as `index=2;class=supplyThatIsConsumed;type=toner;unit=percent;maxcapacity=100;level=75;colorantname=black;`, with a description, "Black Toner", for each. `ippeveprinter` reports these, with a waste toner tank and black toner, in the captures from the CUPS container and the scripted printer of 2026-11-17 and 2026-11-20. The level is in the entry's unit, out of `maxcapacity`; a level of `-2` means unknown and `-3` means "some remaining".
- **`marker-names`, `marker-types`, `marker-colors`, `marker-levels`, `marker-low-levels` and `marker-high-levels`:** CUPS's own attributes, in parallel lists, levels in percent, colours as `#RRGGBB` (several for a tri-colour cartridge, `none` for a waste tank). CUPS queues report them only when their backend has, which the `ipp` and `snmp` backends do while a job prints, so the levels may be as old as the last job. Many AirPrint printers report them too. No capture has them yet: the HP's was taken only for its details.
- **`printer-alert` and `printer-alert-description`** (PWG 5100.9): the printer's alert table, Printer MIB codes with a severity and a group. Few printers report it, and none of those tested do. What it says, a printer also says through `printer-state-reasons`.

What Windows reports:
- **The spooler's status flags** give toner low and empty, paper out and jammed, door open, and more, already reasons. They give no levels.
- **Bidirectional communication (`IBidiSpl`),** the `\Printer.Consumables` schema, gives levels for queues whose driver supports it: WSD queues and v4 drivers with a bidi extension. It is COM, as Print Tickets were ([ADR 0031](0031-windows-print-tickets.md)), and what the HP's queues answer is unexamined.
- **Queues with an IPP route** ([ADR 0027](0027-direct-ipp-for-windows-queues.md), [ADR 0036](0036-wsd-queues-over-ipp.md)) already ask the network printer for its details and to identify itself, when `WindowsOptions.PrintPdfOverIpp` is on. The same printer can be asked for its supplies.

The names and shape become a commitment at 1.0, which is the reason to settle them now, though a property added after 1.0 breaks no code ([ADR 0044](0044-room-to-grow-after-1-0.md)).

## Decision

Owner, 2026-12-01: "I'd like everything to proceed without waiting for 1.0": D1 to D4, D6 and D7 as recommended, and D5 changed so bidi is examined and built now, not left to a later amendment.

**D1. Where supplies are given.** Recommended: on `PrinterStatus`, as the plan says, as `IReadOnlyList<PrinterSupply> Supplies`, empty when the printer reports none or the print system can't read them.
- **One read gives everything:** the status request already goes to the printer; its supplies come in the same request.
- **The watch members give them too,** so a kiosk following a printer learns that its toner ran low without a second loop. See D6.
- **The health check has them** with no change to its API. See D7.
- *Alternative:* `IPrinter.GetSuppliesAsync`, a member of its own with a default implementation that returns none. It keeps status reads as they are, but a kiosk then polls twice, and the health check needs a second call.

**D2. What a supply says.** Recommended: a new record, `PrinterSupply`, with only what both IPP sources give and what an application draws or alerts on:

| Property | Type | What |
|---|---|---|
| `Name` | `string` | The printer's name for it, such as "Black Cartridge": `printer-supply-description` or `marker-names`. Its type when the printer gives no name |
| `Type` | `string` | What it is, as an IPP keyword: `toner`, `ink`, `ink-cartridge`, `toner-cartridge`, `waste-toner`, `waste-ink`, `opc`, `fuser`, `staples` and the rest of the Printer MIB's supply types, written as CUPS writes them, with hyphens; `other` when unsaid |
| `Level` | `int?` | How full it is, in percent, 0 to 100; `null` when the printer doesn't know, or knows only that some remains |
| `IsReceptacle` | `bool` | Whether it fills as the printer works, such as a waste tank, so a high level means it needs emptying, not that it is full of ink |
| `Colors` | `IReadOnlyList<string>` | Its colours as `#RRGGBB`, several for a tri-colour cartridge, none when it has no colour or the printer doesn't say |

- **Strings for the type, not an enum,** as for `StateReasons`: the Printer MIB lists over thirty supply types and printers add their own. The guide lists the common ones.
- **No low level:** `marker-low-levels` has no counterpart in `printer-supply`, and the printer says a supply is low through its reasons, `toner-low-warning` or `marker-supply-low-warning`. A `LowLevel` can be added later without breaking anything.
- *Alternatives:* an enum for the type, which grows with every printer that adds one; or the raw attribute values, which leaves every application to parse the Printer MIB's format.

**D3. Which attributes, and how they are read.** Recommended:
- **`printer-supply` first,** as it is the PWG's standard and says which supplies are receptacles and in what unit; **`marker-*` when a printer gives no `printer-supply`,** as CUPS queues do. Never both, so a supply isn't listed twice.
- **Levels as percent:** `level` × 100 / `maxcapacity`, rounded, clamped to 0 to 100. A negative level or capacity is unknown, `null`.
- **Types** from `printer-supply`'s Printer MIB names, `wasteToner` and `inkCartridge`, written as `marker-types` writes them, `waste-toner` and `ink-cartridge`. **Receptacles** are `class=receptacleThatIsFilled` in `printer-supply`, and types starting `waste-` in `marker-types`.
- **Colours** from `marker-colors`; from `printer-supply`'s `colorantname`, only `black`, `cyan`, `magenta` and `yellow`, as their usual `#RRGGBB`; others none.
- **A supply that can't be read is left out, never a failure:** a status read doesn't fail because one entry of `printer-supply` is malformed. The rest of the status is read as strictly as today.
- **One request:** the six attributes are added to the status's Get-Printer-Attributes request; small, so a poll every second costs little more.

**D4. Alerts.** Recommended: no new type. The printer's alerts are its `StateReasons`, with their severity in the keyword, as today; the guide gains a section listing the common ones and what each means. `printer-alert` is left for later: few printers give it, none of those tested do, and it repeats what the reasons say in the Printer MIB's codes.
- *Alternative:* a `PrinterAlert` record parsed from `printer-alert`, with its code, severity and group, empty for nearly every printer today.

**D5. Windows.** Decided: both routes, now (the recommendation was the IPP route now and bidi after an examination):
- **Queues with an IPP route** ask the network printer for its supplies, as they ask it for its details. The answer is kept for 60 seconds, a failure too, so a printer that is off doesn't slow each status read, and the watch's reads, to a network request. A failure leaves the supplies empty: the status still comes from the spooler.
- **Other queues ask their driver,** through bidirectional communication's `\Printer.Consumables`, where the driver supports it. What drivers answer is examined while it is built, with [tools/windows-queue-report](../../tools/windows-queue-report/README.md) against the queues on hand, and recorded here; a queue whose driver doesn't answer gives no supplies, and its low and empty toner, paper and door are reasons already. Kept 60 seconds as the IPP route's are.
- *Alternatives:* bidi after an examination, in an amendment (the recommendation); or no supplies on Windows until bidi is decided.

**D6. Watches.** Recommended: a change in the supplies, any supply's name, type, level or colours, or a supply added or gone, counts as a change, so `WatchStatusAsync` gives a new status for it. Levels move a little with each job, a few statuses for each, which is what a kiosk showing levels wants.
- *Alternative:* only a supply crossing into or out of empty counts, which saves statuses but hides a level that is going down.

**D7. The health check.** Recommended: the supplies go in its result's data, under `supplies`, and don't change its status. A printer low on ink still prints; an application that wants low toner to mark it degraded can check `toner-low-warning` itself, which the guide shows.
- *Alternative:* degraded when any supply is empty or a reason ends `-warning`, which makes a busy office's health endpoint amber most of the week.

Not proposed: a metric for supply levels. An observable gauge would need the printer's ID as an attribute, which [ADR 0065](0065-tracing-and-metrics.md) keeps off metrics, and the health check's data already gives them to a monitoring tool.

### Public API (additive)

- `PrinterSupply`, a sealed record with the five properties of D2.
- `PrinterStatus.Supplies`, `IReadOnlyList<PrinterSupply>`, empty by default, so other `IPrinter` classes keep compiling.

### Tests and docs

- **Unit tests:** both IPP sources, units other than percent, unknown and "some remaining" levels, receptacles, colours, a malformed entry left out, `printer-supply` preferred over `marker-*`; Windows through a fake IPP route, with the 60 seconds and a failure kept; watches reporting a level's change; the health check's data.
- **The scripted printer** reports supplies set by the scenario, and a harness scenario reads them, then follows the printer while a level falls.
- **Against the CUPS container:** `ippeveprinter`'s supplies over direct IPP. The CUPS queues, on the capture backend, report none; checked as empty.
- **On the HP, in the sign-off:** its supplies over IPP and through its WSD queue's route, with the attributes captured, which settles whether it gives `printer-supply`, `marker-*` or both. D3 is amended if it shows a reason to.
- **Docs:** the guide "Print options and jobs" gains supplies and alerts under "Follow a printer"; the CLI's status output lists supplies; the changelog.

## What building found (2026-12-01)

Built the same day, as decided. What the code and the printers on hand showed:

- **Bidirectional communication, on three queues,** asked for `GetAll` on `\Printer.Consumables` from a scratch script, then through Latiprimere's own calls:
  - **A Canon TS7500i on a WSD port** answered each cartridge's `Level` (an integer, percent), `Type` (`Ink`), `Color` (`Black`, or `Color` for its tri-colour cartridge), `Model` and `Installed`. Its status gives "Black: 70% (ink)" and "Color: 80% (ink)".
  - **The HP ENVY on a TCP/IP port with Microsoft's PCL3 class driver** answered the request with an error and no values: no supplies, as its driver doesn't report them.
  - **Microsoft Print to PDF** refuses the request (`ERROR_NOT_SUPPORTED`): no supplies.
- **How the driver's answers are read:** the consumable's name in the schema is its name; `Type` becomes a keyword as `printer-supply`'s types do (`Ink` gives `ink`, `WasteInk` gives `waste-ink`); `Color` gives the usual colour for `Black`, `Cyan`, `Magenta` and `Yellow`, and all three for `Color`; one the driver says isn't installed is left out. The COM objects are called through their function tables, as the Print Ticket streams are, so Native AOT still works.
- **Windows reads the IPP route first, then the driver,** when the IPP printer can't be reached or gives no supplies. One read runs at a time, and a status waits for it at most five seconds, giving what was kept before while a slow read goes on. A failure is logged at debug level, as it can come once a minute.
- **SharpIppNext reads an octet string as its own `OctetString` type,** not a string or bytes. The unit tests built attributes by hand and passed; the harness scenario against the scripted printer found it, and the reader takes all three now.
- **The status read uses the raw attribute list,** as SharpIppNext's typed attributes have no supplies, so the state and the supplies come in one request. Tests' fake IPP client gives the state attributes from its typed ones when a test sets no raw list, so the status tests written before needed no change but the one that checks the attributes asked for.
- **The CLI sample had no status command;** `status` is added, with supplies, and the Examples sample's `supplies` is the guide's example.

Not checked yet: supplies from a network printer over IPP, as none announced itself on the network that day; `ippeveprinter`'s in the CUPS container; and a CUPS queue's `marker-*` from a real printer's backend. The HP over IPP and through its WSD queue are added to the sign-off.

## Consequences

- **New public API:** `PrinterSupply` and `PrinterStatus.Supplies`. Supply types are strings, so printers that add their own need no new release.
- **Status reads ask for six more attributes,** and Windows queues with an IPP route make a network request for supplies at most once a minute.
- **Supplies may be old on CUPS queues,** as CUPS learns them only while printing; the guide says so.
- **Windows gives levels through the IPP route and through drivers that answer bidi;** other Windows queues report low toner as a reason, as today.
- **Alerts stay as reasons,** with a guide to them; `printer-alert` waits for printers that report it.
- **Plan item 4 is done when built,** on every print system.
