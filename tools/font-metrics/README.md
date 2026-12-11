# Standard font metrics

`generate-standard-font-metrics.py` writes `src/Latiprimere.Documents/Fonts/StandardFontData.cs`: the widths, kerning pairs and vertical metrics of PDF's standard 14 fonts, which `Latiprimere.Documents` measures and wraps text with ([ADR 0078](../../docs/decisions/0078-documents-page-model-and-pdf.md), D3). The fonts themselves aren't embedded: every PDF reader has them.

The generated file is committed, so building Latiprimere needs neither the script nor its inputs. Run it again only to change what the tables hold.

## What it reads

| Input | Where it comes from | Licence |
|---|---|---|
| The 14 Core AFM files and `MustRead.html` | Adobe's Core 14 AFM set. Adobe's own download is gone; Apache PDFBox carries the same files, in `pdfbox/src/main/resources/org/apache/pdfbox/resources/afm/` on the `trunk` branch of [apache/pdfbox](https://github.com/apache/pdfbox) | Adobe's notice in `MustRead.html`: free to use, copy and change, if the copyright notices stay, changes are marked, and the notice goes with them |
| `glyphlist.txt` and `zapfdingbats.txt` | The Adobe Glyph List, [adobe-type-tools/agl-aglfn](https://github.com/adobe-type-tools/agl-aglfn) | BSD-3-Clause, in each file's header |

## What it writes

For each font:

- its ascender, descender, cap height, x-height, and underline position and thickness, from the AFM header;
- the width of each byte's glyph. For the 12 text fonts the bytes are WinAnsiEncoding's, matched to glyphs by Unicode through the Adobe Glyph List; 0xA0 is shown with the space and 0xAD with the hyphen, as ISO 32000-1 annex D has them. Symbol and ZapfDingbats use their own built-in encodings;
- the kerning pairs, as byte pairs;
- for Symbol and ZapfDingbats, which byte shows each Unicode character.

All values are in thousandths of the font's size, as the AFM files give them.

The file starts with Adobe's copyright notices, Adobe's notice paragraph unmodified, a note that the data is modified from the AFM files, and the Adobe Glyph List's licence. `THIRD-PARTY-NOTICES.txt` gives the same texts, so they travel in every package.

## Running it

Python 3, with its standard library only. Put the AFM files in one folder and the two glyph lists in another, then from the repository's root:

```bash
python -I tools/font-metrics/generate-standard-font-metrics.py <afm-folder> <agl-folder> src/Latiprimere.Documents/Fonts/StandardFontData.cs
```

`-I` keeps Python from loading modules from the input folders. Then build `Latiprimere.Documents` and run its tests: `StandardFontMetricsTests` checks widths and kerning pairs against values read from the AFM files.
