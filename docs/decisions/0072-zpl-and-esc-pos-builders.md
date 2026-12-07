# 0072: ZPL and ESC/POS builders

- Status: Accepted
- Date: 2026-12-07

## Context

[ADR 0053](0053-document-generation-companion.md) accepted document generation as a companion product, `Latiprimere.Documents.*`, in stages. Stage 1 is "ZPL and ESC/POS builders: text in the printer's fonts, barcodes and QR codes in the printer's own commands, images as raster commands, cut, feed and the cash drawer", in a package `Latiprimere.Documents.Commands` that references `Latiprimere.Abstractions` at most. ADR 0053 asked for an ADR for the builders' API before they are built. It is the next item, now that nothing waits for 1.0 (owner, 2026-12-01). Owner, 2026-12-07: "Draft the ADR".

Why now:
- **A developer who saw the announcement** printed PDF labels to a Zebra, found them poor, and moved to sending ZPL themselves. [ADR 0071](0071-vector-pdf-printing-on-windows.md)'s spike showed a Zebra driver turns any page into one bitmap, so drawing the page another way doesn't help. The labels guide now says raw ZPL is the best choice where it can be generated. Today "generated" means by hand: the guide's [ZPL](../site/guides/labels-and-receipts.md#a-shipping-label-in-zpl) and [ESC/POS](../site/guides/labels-and-receipts.md#a-receipt-in-esc-pos) examples are strings and byte arrays.
- **Stages 2 and 3 build on it:** stage 3 renders documents to these languages, using these commands.

What writing the languages by hand gets wrong, and a builder can get right:
- **Escaping.** In ZPL, `^` and `~` in a field's data start a command, so "Fish ^ Chips" breaks the label. `^FH` with hex escapes is the fix.
- **Characters.** ZPL takes UTF-8 only after `^CI28`, which older firmware lacks. ESC/POS has no UTF-8 on most printers: text goes in a code page chosen with `ESC t`, and a character outside it prints as something else.
- **Barcode data.** EAN-13 needs 12 or 13 digits and a correct check digit; Code 128 takes ASCII only. A printer given bad data prints nothing, or a barcode that doesn't scan, and says nothing.
- **Images.** A logo has to become 1-bit rows, packed, in ZPL's `^GF` (hex, or Zebra's compressed Z64) or ESC/POS's `GS v 0`, with widths rounded to whole bytes.
- **Units.** Both languages place things in dots, so a layout in millimetres needs the printer's resolution: 203, 300 or 600 dpi for a Zebra, 180 or 203 for most receipt printers.

What exists:
- **`PrintContent.FromRaw`** sends bytes unchanged on every print system: the spooler's `RAW` data type, CUPS's raw queues, and `application/octet-stream` over IPP ([labels and receipts guide](../site/guides/labels-and-receipts.md)).
- **Internal to `Latiprimere.Ipp`:** a PNG decoder (`PngDecoder`, `PngReader`, with Adam7 and every bit depth), and packing grey rows into 1-bit ones with an 8 × 8 Bayer dither or a threshold (`RasterPixels`, [ADR 0034](0034-raster-encoders.md), [ADR 0067](0067-reverse-orientations-and-more-colour-modes.md)'s `BiLevel`). ADR 0053 already chose to share the PDF writer's source the same way, compiled into both assemblies, rather than make it public.
- **No JPEG decoder:** JPEGs are passed through into PDFs, never decoded ([ADR 0047](0047-printing-images.md)).
- **No printer on hand** speaks either language. The owner has the ZDesigner ZD421 driver installed on a FILE: port, which takes GDI drawing and writes ZPL, but no Zebra and no receipt printer.

The languages:
- **ZPL II** (Zebra Programming Language): a label is `^XA` … `^XZ`; `^PW` and `^LL` set its width and length in dots; `^FO` places a field; `^A0` is the scalable font; `^FD` … `^FS` is a field's data; `^GB` draws boxes and lines; `^BC`, `^B3`, `^BE`, `^B8`, `^BU` and `^BQ` are Code 128, Code 39, EAN-13, EAN-8, UPC-A and QR; `^BY` sets the bar width; `^GF` is a graphic; `^PQ` the number of copies; `^CI28` UTF-8. Other makers' label printers (Honeywell, SATO, TSC, Godex) often take ZPL as an emulation.
- **ESC/POS** (Epson's command set for receipt printers): `ESC @` resets; `ESC a` aligns; `ESC E`, `ESC -` and `GS !` set bold, underline and size; `ESC t` the code page; `GS k` prints a barcode, `GS ( k` a QR code; `GS v 0` a raster image; `ESC d` feeds lines; `GS V` cuts; `ESC p` opens the cash drawer. Most receipt printers take it, Epson's own and many others'. Star's StarPRNT and Star Line modes are different languages, though Star printers can be switched to ESC/POS.

## Decision

Owner, 2026-12-07: "Accept ADR 0072": D1 to D9 as recommended.

**D1. Two builders, writing commands, not a page model.** Recommended: a `ZplLabel` and an `EscPosReceipt`, each a builder whose methods add commands in order and return the builder, and which ends as `PrintContent`:

```csharp
ZplLabel label = new ZplLabel(new ZplLabelSettings { Dpi = 203, WidthMillimeters = 102, LengthMillimeters = 152 });

label.Text(x: 40, y: 40, $"Order {orderNumber}", ZplFont.Scalable(heightDots: 60))
	 .Code128(x: 40, y: 140, orderNumber, heightDots: 120)
	 .QrCode(x: 520, y: 40, trackingUrl, magnification: 5)
	 .Box(x: 30, y: 30, widthDots: 752, heightDots: 1150, thicknessDots: 4)
	 .Image(x: 40, y: 300, logo);

IPrintJob job = await printer.SubmitAsync(label.ToPrintContent(copies: 2), PrintOptions.Default);
```

```csharp
EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { PaperWidthDots = 576, CodePage = EscPosCodePage.Windows1252 });

receipt.Align(EscPosAlignment.Center).Image(logo).Bold().Size(2, 2).Line("Corner Café").Normal()
	   .Align(EscPosAlignment.Left).Columns("Flat white", "3.20").Columns("Croissant", "2.80")
	   .Feed(1).Bold().Columns("Total", "€6.00").Normal()
	   .QrCode(receiptUrl, moduleSize: 6)
	   .Cut().OpenCashDrawer();

await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
```

- **Builders over the languages, not a layout:** a caller places things where they want them, in the printer's terms. Laying out a document once for several outputs is stage 2 and 3's job, and will use these.
- **Positions and sizes in dots,** as both languages take them, so nothing is rounded twice. `ZplLabel.Dots(millimetres)` and `EscPosReceipt.Dots(millimetres)` convert at the builder's resolution, for callers who think in millimetres.
- **Errors when the method is called,** not on the printer: bad barcode data, a character the encoding can't take, a field off the label. `ArgumentException`, naming what and why.
- **An escape hatch:** `Raw(string)` on `ZplLabel` and `Raw(ReadOnlySpan<byte>)` on `EscPosReceipt` add commands the builder doesn't have, such as darkness, a printer's stored formats or a vendor's extensions, unchecked.
- *Alternatives:* one builder for both languages, which would offer only what they share and hide what makes each useful (ZPL's free placement, ESC/POS's flowing lines); or a document model now, which is stage 2.

**D2. What `ZplLabel` has.** Recommended, for ZPL II:
- **The label:** width and length from `ZplLabelSettings` (`^PW`, `^LL`), its resolution, and its home (`^LH`). UTF-8 (`^CI28`) on by default, with `Encoding = ZplEncoding.Cp850` for printers older than that.
- **Text:** `Text(x, y, text, font)`, with the scalable font `^A0` at a height and width in dots, the printer's bitmap fonts `A` to `H` by letter, a font stored on the printer by name (`^A@`), and rotation by quarter turns. Every field's data is escaped with `^FH`. `TextBlock(x, y, width, lines, text, font)` wraps in a box (`^FB`), with alignment.
- **Lines and shapes:** `Box`, `Line` (a box one side thin), `Circle` (`^GC`) and `Ellipse` (`^GE`), black or white, and a field printed white on black (`^FR`).
- **Barcodes:** Code 128 (`^BC`), Code 39 (`^B3`), EAN-13 (`^BE`), EAN-8 (`^B8`), UPC-A (`^BU`), interleaved 2 of 5 (`^B2`), QR (`^BQ`), Data Matrix (`^BX`) and PDF417 (`^B7`), with the bar width (`^BY`), height, rotation, and the human-readable line on or off. The check digit is worked out when it is left off, and checked when it is given.
- **Images:** `Image(x, y, MonochromeImage)` as `^GFA`, compressed as Z64 (Deflate, Base64 and a CRC), usually far smaller than hex for a label's mostly white images; `ZplImageEncoding.Hex` for printers that don't take Z64.
- **The job:** `ToPrintContent(copies)` ends the label with `^PQ`. Several labels in one job: `ZplLabel.Combine(labels)`, one after another.
- **Not now:** the printer's settings (darkness `~SD`, speed `^PR`, media type `^MT`, tear-off `~TA`), which belong to the printer's setup and come with plan.md's item 14 or through `Raw`; stored formats (`^DF`, `^XF`); RFID.

**D3. What `EscPosReceipt` has.** Recommended, for Epson's ESC/POS as its TM-T88 and TM-T20 take it:
- **The receipt:** `EscPosSettings` with the paper's printable width in dots (576 for 80 mm, 384 for 58 mm, at 203 dpi), the characters per line in font A, and the code page. It starts with `ESC @`.
- **Text:** `Text`, `Line` (with a line feed), `Bold`, `Underline`, `Inverse`, `Size(width, height)` from 1 to 8, `Font(A or B)`, `Align`, and `Normal()` to reset the style. `Columns(left, right)` pads to the line's width, and `Columns(widths, values)` for more, measured in characters of the current size.
- **Code pages:** text encoded in the code page chosen (`ESC t`): PC437, PC850, PC858 (850 with the euro), Windows-1252 and others the Epson manual lists, by name. A character the code page lacks throws, rather than printing `?`, unless `UnknownCharacter = '?'` is set. .NET's code page encodings come from `System.Text.Encoding.CodePages`, which is AOT safe.
- **Barcodes:** `GS k` for Code 128, Code 39, EAN-13, EAN-8, UPC-A and ITF, with height, width and where the human-readable text goes; QR (`GS ( k`, model 2), with module size and error correction; PDF417 (`GS ( k`). Checked as in D2. Data Matrix isn't offered for ESC/POS now, as few receipt printers take it.
- **Images:** `Image(MonochromeImage)` as `GS v 0`, in bands, as some printers limit the rows they take in one command; wider than the paper throws.
- **Paper and drawer:** `Feed(lines)`, `Cut(partial)` (`GS V`, feeding to the cutter first), and `OpenCashDrawer(pin)` (`ESC p`).
- **Not now:** page mode (`ESC L`), which places things freely and few receipts need; NV graphics stored on the printer; status reads back from the printer, which `FromRaw` can't do.

**D4. Images.** Recommended: a `MonochromeImage` type, a width, a height and packed 1-bit rows, black as 1, made:
- **from a PNG,** with `MonochromeImage.FromPng(stream, options)`, through the PNG decoder `Latiprimere.Ipp` already has, compiled into this package as well from the same source, as ADR 0053 chose for the PDF writer;
- **from grey pixels** an application already has, with `FromGray(pixels, width, height, options)`;
- **from 1-bit rows** as they are, with `FromPackedRows`.

`MonochromeImageOptions` choose a threshold (the default, 50%, so logos and text stay sharp, as `BiLevel` does) or a Bayer dither for photos, and an optional size to scale to, in dots, so a logo can be sized in millimetres at the printer's resolution. Transparent pixels are white.

- **No JPEG,** as there's no decoder, and logos are rarely JPEGs: the guide says to convert one to PNG.
- *Alternative:* taking `System.Drawing` or SkiaSharp bitmaps, which would bring a dependency into a package that has none.

**D5. Checking text and barcode data.** Recommended: the builders check what they can, before anything reaches a printer:
- **Barcodes:** the characters each symbology takes, the length, and check digits, worked out or verified.
- **QR, PDF417 and Data Matrix:** the data's length against what the symbol can hold at the error correction chosen.
- **Text:** characters the encoding can't take.
- **ZPL fields that start off the label** (`^FO` beyond `^PW` or `^LL`).

What they can't check: whether text runs off the edge, which needs the printer's font metrics, and whether a given printer has a given font or symbology. The docs say so.

**D6. The package.** Recommended:
- **`Latiprimere.Documents.Commands`**, one namespace of the same name, referencing `Latiprimere.Abstractions` for `PrintContent` and nothing else but `System.Text.Encoding.CodePages`.
- **In this repository, versioned and released with the core packages,** with the same number, as the changelog says "All the packages share one version number". Its own section in the changelog and the site's guides.
- **The same rules as the core** (ADR 0053): .NET 10 and 11, Native AOT and trimming, PublicAPI files, the split licence, CONTRIBUTING.md's conventions.
- **Output:** the builders hold their commands in memory and `ToPrintContent()` gives a seekable `MemoryStream`, which a busy network printer's retry and Windows copies need (labels and receipts guide). A label or receipt is kilobytes, an image a few hundred at most. `WriteTo(Stream)` for callers who send it another way.
- *Alternative:* two packages, one per language, which would double the packaging for a few hundred lines each.

**D7. Testing.** Recommended:
- **Byte for byte:** each command against what the Zebra ZPL II and Epson ESC/POS manuals give, as expected strings and bytes.
- **Images decoded apart from the encoder:** a reader in the tests for `^GF` hex and Z64, and for `GS v 0`, checking the pixels round-trip, as run-length encoding is tested.
- **Barcode check digits** against published examples (GS1's).
- **Through Latiprimere:** each builder's output sent with `FromRaw` to the Windows test queues and the scripted IPP printer, which accept raw data.
- **On real printers, later:** a Zebra and an Epson-compatible receipt printer join the sign-off when the owner has them, as ADR 0053 said. Until then, the docs say the output follows the manuals and hasn't been tried on paper.

**D8. Docs and samples.** Recommended:
- **The labels and receipts guide** shows the builders first, and keeps the hand-written examples as "without the builders".
- **A reference section** for the package, generated as the others are.
- **The Examples sample** gets a label and a receipt.
- **The demo app** gets a page that builds a sample label and receipt and sends them to the printer chosen, and shows the commands as text. Built with the package, as the demo is where every feature is tried (ADR 0068).

**D9. When.** Recommended: now, on a branch the owner creates, the package and tests first, then docs, samples and the demo page. The API reviewed in the same PR, as the core's additions are.

## Consequences

- **A new package, `Latiprimere.Documents.Commands`,** beside the core, which no core package references. The core and its API don't change.
- **The PNG decoder's source is compiled into a second assembly,** as ADR 0053 planned for the PDF writer. A change to it must keep both building and passing.
- **Printing ZPL and ESC/POS by hand still works,** and the guide keeps showing how.
- **What is promised is the manuals' commands,** not how every printer reads them. Emulations differ: another maker's printer may lack a symbology, Z64 or `^CI28`, and ESC/POS dialects differ in code pages and barcodes. Each builder has a setting for the common fallbacks (hex images, CP850), and `Raw` for the rest.
- **Not tried on paper** until a Zebra and a receipt printer are on hand; the sign-off gains them then.
- **plan.md** marks stage 1 built when it is, and its items 14 (label printer settings) and AppSocket (raw printing over port 9100) can then use these builders in their examples.
- **Trademarks:** ZPL and Zebra are Zebra Technologies' marks, ESC/POS Seiko Epson's. The package names the languages it writes, in its types and docs, as any library for them does; whether that needs a notice is checked before the package is released.

## What building found (2026-12-07)

Built the same day, on `feature/zpl-esc-pos-builders`, as decided. What the code showed:

- **The PNG decoder is shared by splitting it, not by making it public.** Row decoding, unfiltering and Adam7 moved from `PngDecoder` to a new `PngRows`, which hands out each row as 8-bit grey or colour over white; `PngDecoder` keeps what only the PDF writer needs. The package compiles `PngReader`, `PngRows` and their helpers from `Latiprimere.Ipp`'s source (D6), and `Latiprimere.Ipp` behaves as before: its PNG tests pass unchanged but for the moved methods' names.
- **The decoder's messages moved to their own resource file,** `ImageMessages.resx`, which both assemblies embed. The resource generator can't name a class for a file linked from another project, so the package reads it through a small class written by hand; a test checks a message resolves at run time.
- **No `System.Text.Encoding.CodePages` reference is needed.** D6 named it, but `CodePagesEncodingProvider` is part of the runtime from .NET 5 on, and trims safely, so the package references `Latiprimere.Abstractions` and nothing else.
- **A damaged or non-PNG file throws `PrintException`,** as `PrintContent.FromPng` and the rest of the library do for a bad document. D4's `ArgumentException` covers arguments: barcode data, text, layout, sizes.
- **The builders hold their commands in an `ArrayBufferWriter<byte>`,** not a `MemoryStream`, so they aren't disposable and need no `using`; `ToPrintContent` still gives a seekable stream (D6).
- **A ZPL field block breaks lines with `\&`,** not a line feed, and reads a backslash as the start of a code, so `TextBlock` writes line breaks as `\&` and doubles backslashes.
- **A stored font's file must name its drive,** such as `E:`. The check and its message didn't agree at first; a test caught it.
- **The demo's raw samples are built, rather than a new page added (D8).** The Print tab already chooses a printer, offers a ZPL label and an ESC/POS receipt, sends them, and shows raw data as text with its control codes escaped. Its two samples are now built by `ZplLabel` and `EscPosReceipt` when chosen, in place of the fixed files, which are removed. A separate page would have been a second way of doing the same.
- **Through Latiprimere (D7):** a new end-to-end scenario, `ipp.submission.built-label-and-receipt`, sends a built label and receipt, with code pages, barcodes, QR codes and images, to the scripted IPP printer, which receives both byte for byte. It runs on every runner and in the Native AOT check. The Examples' scenario sends the guide's label and receipt to CUPS's Raw queue. The Windows queues take raw data through the same path as before, which their tests already cover, so the builders' bytes add nothing there.
- **The hand-written examples stay in the Examples sample** as `PrintHandWrittenLabelAsync` and `PrintHandWrittenReceiptAsync`, run as `hand-label` and `hand-receipt`, and the guide shows them under "Without the builders".
- **Not tried on paper yet:** no Zebra or receipt printer is on hand. The output follows the manuals, and the guide says printers differ.
