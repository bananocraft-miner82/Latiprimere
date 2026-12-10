# Barcode tables

`generate-pdf417-patterns.py` writes `src/Latiprimere.Documents/Barcodes/Pdf417Patterns.cs`: PDF417's bar-and-space patterns, the 929 codewords of each of its three clusters, which `Latiprimere.Documents` draws PDF417 symbols with ([ADR 0078](../../docs/decisions/0078-documents-page-model-and-pdf.md), D8). The other symbologies' tables are short enough to be written in their encoders, in the same folder.

The generated file is committed, so building Latiprimere needs neither the script nor its input. Run it again only to change what the table holds.

## What it reads

| Input | Where it comes from | Licence |
|---|---|---|
| `PDF417.cs` | ZXing.Net's PDF417 encoder, `Source/lib/pdf417/encoder/PDF417.cs` on the `master` branch of [micjahn/ZXing.Net](https://github.com/micjahn/ZXing.Net). The table is ISO/IEC 15438's | Apache-2.0, in the file's header: "Copyright 2006 Jeremias Maerki in part, and ZXing Authors in part" |

## What it writes

The `CODEWORD_TABLE` arrays, as `Pdf417Patterns.Clusters`: three arrays of 929 numbers, each a codeword's 17 modules, the first module in the highest bit, 1 for a bar. Each pattern is checked before it is written:

- 17 modules, starting with a bar and ending with a space;
- four bars and four spaces, each 1 to 6 modules wide;
- in the cluster its widths give, as ISO/IEC 15438 works it out;
- no pattern twice in a cluster.

Nothing else is taken from the file. The generated file starts with ZXing.Net's copyright and licence notice, unmodified, and a note of what was taken and how it was changed. `THIRD-PARTY-NOTICES.txt` names it too, with the Apache licence's text, so the notice travels in every package.

## Running it

Python 3, with its standard library only. Download `PDF417.cs` into a folder of its own, then from the repository's root:

```bash
python -I tools/barcode-tables/generate-pdf417-patterns.py <folder>/PDF417.cs src/Latiprimere.Documents/Barcodes/Pdf417Patterns.cs
```

`-I` keeps Python from loading modules from the input's folder. Then build `Latiprimere.Documents` and run its tests: `BarcodeRenderingTests` draws PDF417 symbols and has ZXing.Net's reader scan them.
