# 0089: Documents stage 2b: embedded TrueType and OpenType fonts

- Status: Accepted (owner, 2026-12-25: "Accept all five")
- Date: 2026-12-25

## Context

[ADR 0053](0053-document-generation-companion.md)'s stage 2b: "Embedded TrueType and OpenType fonts, subset, for Latin, Greek, Cyrillic and CJK text", in `Latiprimere.Documents`, with no new dependencies, roughly 2–3 weeks. Stage 2 ([ADR 0078](0078-documents-page-model-and-pdf.md)) wrote only the standard 14 fonts, unembedded, for Windows-1252, and left room for this stage. Owner, 2026-12-25: "Put together a plan for implementing the next item in the list: Documents: stage 2b (embedded TrueType and OpenType fonts)", on `feature/embedded-truetype-opentype-fonts`.

**What stage 2 left ready for it:**
- **Text is measured and written through `IDocumentFont`,** an internal interface whose codes are `ushort`s, so glyph indexes fit (ADR 0078, D3).
- **The PDF writer writes its fonts when the document ends,** reserving each one's object number on the first page that uses it. A subset can wait until every character the document uses is known, while the pages are still written as they come.
- **Templates set `assets/` aside for fonts** ([ADR 0079](0079-document-templates.md), T2).

**What the code needs before another font can be used:**
- **Characters, not code points:** `IDocumentFont.TryEncode` takes a `char`, and `TextShaper` replaces every surrogate pair with the missing character, so nothing outside the Basic Multilingual Plane can print, CJK's Extension B and later among it.
- **`TextDrawer` throws `NotSupportedException`** for a font that isn't one of the standard 14, and splits a fragment's codes into bytes.
- **Justified text uses PDF's `Tw`,** which only acts on the single-byte code 32 (ISO 32000-1, 9.3.3). An embedded font's text is in two-byte codes, so `Tw` would do nothing.
- **Lines break at spaces, after hyphens and dashes, and at line breaks.** Chinese and Japanese have no spaces, so a paragraph would be one word, cut wherever the width runs out.
- **`FontFamily` is compared by name,** and has only the five standard families. Two font files can share a name.
- **Templates name families from a fixed list** (`TemplateNames.Families`), and so does the designer (`FontChoice`). The owner asked for the system's fonts in the designer (ADR 0081's amendment of 2026-12-21), which that amendment left for this stage.

**What embedding means in PDF:** a font that isn't one of the standard 14 is embedded as a font program, with its widths, a descriptor of its metrics, and, for text that can be copied and searched, a map from its codes back to Unicode. For any script beyond 256 characters, that is a Type0 font with two-byte codes. Embedding only the glyphs a document uses, a subset, keeps a PDF small: a CJK font is 10 to 20 MB whole, and a receipt in it uses a few dozen glyphs.

## Decision

Accepted 2026-12-25, D1 to D14 as recommended, and the five questions as recommended (owner: "Accept all five").

**D1. The fonts read.** Recommended:
- **TrueType** (glyf outlines, `.ttf`), **OpenType with CFF outlines** (`.otf`), and **collections** of either (`.ttc`, `.otc`), a face chosen by its index.
- **Variable fonts** at their default instance: glyf's outlines are the default's, and the variation tables are left out of the subset.
- **Refused,** with an `ArgumentException` naming the font and why: WOFF and WOFF2, CFF2 (variable CFF), Type 1, fonts with bitmaps only, and fonts with no Unicode character map. WOFF and WOFF2 are web formats, which a desktop or server rarely has.
- **Character maps** of formats 4 and 12, from the Windows Unicode (3, 1 and 3, 10) or Unicode platform's subtables, the fuller chosen; format 14's variation sequences ignored.

**D2. Embedding licences.** Recommended: each font's OS/2 `fsType` is honoured when it's loaded:
- **Restricted licence embedding** (0x0002) and **bitmap embedding only** (0x0200): refused, naming the font and its restriction.
- **Preview and print** (0x0004), **editable** (0x0008) and **installable** (0): embedded.
- **No subsetting** (0x0100): embedded whole.
- A font with no OS/2 table is taken as installable, as the OpenType specification says.

**D3. The PDF.** Recommended: each face a document uses is one Type0 font with `Identity-H` encoding:
- **TrueType:** a `CIDFontType2` descendant, its subset in `FontFile2`, with `CIDToGIDMap /Identity`.
- **CFF:** a `CIDFontType0` descendant, its subset as a CID-keyed CFF in `FontFile3` with `/Subtype /CIDFontType0C`.
- **Each with** a `W` array of the widths it uses, a `FontDescriptor` (flags, bounding box, italic angle, ascent, descent, cap height and stem width), a subset tag (six letters from the subset's glyphs, `ABCDEF+NotoSans-Regular`), and a `ToUnicode` CMap, so text copies and searches, and so PDF/A is possible later.
- **Codes are the subset's glyph indexes,** handed out in the order the document first uses each glyph, so a page's codes are known when it's written. Components of composite glyphs, and glyph 0, are added when the font is written.
- **The writer's part is shared:** `Latiprimere.Common/Pdf` gains Type0 fonts behind an internal interface, `IPdfEmbeddedFont`, which hands out a glyph's code as it's used and gives the font program, widths and metrics when the document ends. The reader and subsetter implement it in `Latiprimere.Documents`. `PdfFontResource` holds either a standard font or an embedded one.
- **`Latiprimere.Ipp`'s PDFs stay byte for byte as they are,** which ADR 0078's test already checks (D10 there).

**D4. Subsetting.** Recommended:
- **TrueType:** glyf and loca rebuilt with the glyphs used and their components, in the subset's order, loca short or long as the sizes need; hmtx, hhea, maxp and head to match; post as format 3; `cvt `, `fpgm` and `prep` kept, so hinted fonts print as they're meant to at small sizes; name kept; cmap, OS/2, kern, GPOS, GSUB and the variation tables left out, as a CID font doesn't need them. Table checksums and head's `checkSumAdjustment` worked out again.
- **CFF:** the subset's charstrings, with only the global and local subroutines they call, found by walking each charstring, and renumbered with their biases; a name-keyed font made CID-keyed, with one font dictionary; a CID-keyed font's font dictionaries and private dictionaries kept for the glyphs used.
- *Alternative:* CFF fonts embedded whole, which is a fraction of the work but adds the whole font, megabytes for CJK, to every PDF.

**D5. Metrics and kerning.** Recommended:
- **Widths** from hmtx; the ascender, descender, cap height and x-height from OS/2's typographic values, falling back to hhea's and the glyphs' bounds; the underline from post.
- **Kerning** from GPOS's pair adjustments (lookup type 2, formats 1 and 2, with extension lookups) under the `kern` feature, for the script of the text or `DFLT`, and from the `kern` table's format 0 where a font has no GPOS kerning. Off with `TextStyle.Kerning = false`, as now.
- **No GSUB:** no ligatures, no contextual forms, no shaping, as ADR 0053 keeps complex scripts out. Latin, Greek, Cyrillic and CJK print correctly without them.

**D6. Characters.** Recommended:
- **Code points, not `char`s:** `IDocumentFont.TryEncode` takes a `Rune`, and the shaper walks the text by code point, so a surrogate pair is one character.
- **NFC first:** text is normalised to NFC before it's encoded, so a letter written as a base and a combining accent prints as the precomposed letter the font has. Without shaping, a combining mark the font has no precomposed letter for is printed after its base, unpositioned; the guide says so.
- **A character no font of the style has** is refused, or replaced with `TextStyle.MissingCharacter`, as now, the message naming the families tried.
- **Fallback families,** below (question 3).

**D7. Breaking lines.** Recommended:
- **Between CJK characters:** a line may break before or after an ideograph, kana, or a full-width form, as UAX #14's ideographic class does, except before closing punctuation and small kana (`、。」）ー` and their kind) and after opening punctuation (`「（` and their kind). Hangul breaks at spaces, as Korean is written with them.
- **Not supported:** Thai, Lao, Khmer and Myanmar, which break by dictionary, and right-to-left and complex scripts, as ADR 0053 says. Their text would print, unshaped and unbroken; the guide says not to use them.
- **Justified text in an embedded font** spreads its spare room through `TJ`'s adjustments after each space, in place of `Tw`. Standard fonts keep `Tw`, so their PDFs don't change.

**D8. The public API.** Recommended, for the API review:

```csharp
FontFamily noto = FontFamily.Create
(
	"Noto Sans",
	regular:    FontFace.FromFile("NotoSans-Regular.ttf"),
	bold:       FontFace.FromFile("NotoSans-Bold.ttf"),
	italic:     FontFace.FromFile("NotoSans-Italic.ttf"),
	boldItalic: FontFace.FromFile("NotoSans-BoldItalic.ttf")
);

FontFamily chinese = FontFamily.Create("Noto Sans SC", FontFace.FromFile("NotoSansSC-Regular.otf"));

TextStyle style = TextStyle.Default.WithFamily(noto.WithFallback(chinese));
```

- **`FontFace`,** one font file's face: `FromFile(path)`, `FromStream(stream)` and `FromBytes(bytes)`, each with an optional index for a collection. It's read and checked (D1, D2) when it's made, and keeps the file's bytes, so a document can be written later and more than once. `Name` gives its full name from the font's name table.
- **`FontFamily.Create(name, regular, bold, italic, boldItalic)`,** the last three optional. `IsEmbedded` tells it from the standard five, and `Faces` gives them.
- **A family's equality** is its name and its faces' contents, by SHA-256, so two families of one name from different files differ.
- **Missing faces** are made from the regular face (question 2): bold by stroking the outline as well as filling it (text rendering mode 2), italic by slanting it 12°, as word processors and browsers do. Settled in EF-4 against PDFium: the stroke's width, about a thirtieth of the size, and whether bold's advances widen.
- **`WithFallback(params FontFamily[] fallbacks)`** (question 3): a character the family lacks is taken from the first fallback that has it, in the fallback's face for the same bold and italic. Any family can be a fallback, a standard one included; fallbacks of fallbacks aren't followed. A character no family has is D6's.
- **`IDocumentFont` stays internal;** the standard families are unchanged, and code written for stage 2 compiles and prints as it did.
- **Not in the library:** finding the system's fonts by name (question 4). What a server or a container has differs from machine to machine, so an application loads the files it means to use. The designer finds the system's fonts itself (D10).

**D9. Templates.** Recommended:
- **Fonts as assets:** each face's file in `assets/`, named by its SHA-256 and its extension, as images are, so a face used by several families is stored once.
- **A `fonts` list in `document.json`:**

  ```json
  "fonts": [
    { "name": "Noto Sans", "regular": "assets/3f9c….ttf", "bold": "assets/a71e….ttf", "fallbacks": [ "Noto Sans SC" ] },
    { "name": "Noto Sans SC", "regular": { "file": "assets/c02d….otc", "index": 2 } }
  ]
  ```

  A style's `family` names a standard family or one in the list. Names are unique, and can't be a standard family's.
- **Checked when loaded,** as every other problem is, in one `DocumentTemplateException`: a family that isn't standard or listed, a missing asset, a font refused by D1 or D2, a fallback naming no family, and a face larger than `DocumentTemplateLimits` allows, its size settled in EF-5.
- **The schema, the reader, the writer and the source generator's check** follow. The format keeps version 1, as with the panel: the preview has no users. A template saved with embedded fonts can't be read by `11.0.15-preview`.

**D10. The designer** (question 4). Recommended, in this stage:
- **The font list** has the standard five, the template's families, and the system's fonts, each named in its own face.
- **The system's fonts are found by the designer,** in each system's font folders: `%WINDIR%\Fonts` and `%LOCALAPPDATA%\Microsoft\Windows\Fonts` on Windows; `/System/Library/Fonts`, `/Library/Fonts` and `~/Library/Fonts` on macOS; and fontconfig's usual folders on Linux (`/usr/share/fonts`, `/usr/local/share/fonts`, `~/.local/share/fonts`, `~/.fonts`). Each file's name table is read in the background, and faces grouped into families by their typographic family name.
- **Choosing a system font** embeds its faces in the template, so it prints the same elsewhere, as ADR 0081 planned. A font whose licence forbids embedding is shown, greyed, with the reason. **Add font from file…** does the same for a file anywhere.
- **Fallbacks** are set in a family's properties.
- **Whether a template carrying a font may be passed on** is a question for the lawyer, on the owner's private list (below).

**D11. Where the code goes.** Recommended:
- **The reader, the subsetter, `FontFace` and the layout's changes** in `Latiprimere.Documents`, under `Fonts/`: one library uses them, so under [ADR 0085](0085-shared-source-in-latiprimere-common.md)'s rule they move to `Latiprimere.Common` only when a second does.
- **Type0 fonts in the PDF writer** in `Latiprimere.Common/Pdf`, which both PDF writers' users compile.
- **No new dependencies.** Native AOT and trimming, as the rest.

**D12. Fonts are untrusted input.** Recommended: a template's font comes from whoever made the template, so the reader is written as a parser of hostile files:
- every offset and length checked against the table and file it's in, with arithmetic that can't overflow;
- limits: 65,535 glyphs, as the format allows; composite glyphs nested at most 16 deep, with cycles refused; CFF subroutines nested at most 10 deep, as the Type 2 charstring format sets, and a charstring's operand stack at most 48; a face's file at most 64 MB, below what a template allows (D9);
- a broken font throws an `ArgumentException` naming it and what's wrong, never `IndexOutOfRangeException` or a hang. Tests feed it truncated and corrupted files.

**D13. Testing.** Recommended:
- **Small fonts built by a test helper,** a few glyphs each, for the tables' edge cases: character map formats, short and long loca, composite glyphs, kerning in GPOS and kern, `fsType`'s flags, collections, and broken files. They need no licence.
- **Real fonts** (question 1): Noto Sans regular and bold (TrueType) and a subset of Noto Sans SC (CFF, a few hundred KB, the CJK used by the tests), in `tests/Latiprimere.Documents.Tests/Fonts/`, under the SIL Open Font License 1.1, with its text beside them. The subset is made by a script in `tools/test-fonts` with fontTools, kept so it can be made again; the tests never run Python.
- **Through PDFium:** documents in Latin, Greek, Cyrillic, Chinese and Japanese rendered and their pixels checked, as ADR 0078's tests do; their text read back through PDFium's text API, for `ToUnicode`; and each subset read back by the reader.
- **Layout:** CJK line breaks and their exceptions, fallbacks, missing faces made, justified text, surrogate pairs and NFC.
- **Byte for byte:** `Latiprimere.Ipp`'s PDFs and stage 2's standard-font PDFs unchanged, and the strict cross-reference check.
- **Templates and the designer:** fonts written and read back, every problem of D9, and, through `Avalonia.Headless`, a system font chosen and embedded.
- **The Native AOT check.**

**D14. Docs and samples.** Recommended:
- **The guides:** "Making documents"'s "Fonts and characters", with loading, fallbacks and what isn't supported; the template file format's `fonts`; "Designing documents"'s fonts; and the API reference.
- **The Examples sample and the demo:** a document in Greek, Cyrillic and Chinese. The demo and the samples ship Noto Sans (question 1), and for the Chinese a CJK face, which is open until EF-6, with the OFL's text in `THIRD-PARTY-NOTICES.txt`.
- **The changelog, plan.md, progress.md** and the API review in the PR.

### Work packages

On `feature/embedded-truetype-opentype-fonts`, each built, tested and shown to the owner before the next, in one PR at the end, as stage 2 was:

1. **EF-1, reading fonts:** the sfnt container and collections, character maps, metrics, OS/2 and `fsType`, name and post, kerning from GPOS and kern; D12's limits; `IDocumentFont` on `Rune`s.
2. **EF-2, TrueType in the PDF:** the TrueType subsetter; Type0 fonts, `W`, the descriptor and `ToUnicode` in the shared writer; `TextDrawer` for embedded fonts and justified text through `TJ`; `Latiprimere.Ipp`'s bytes unchanged.
3. **EF-3, CFF:** reading CFF, its charstrings and subroutines, the subsetter, and name-keyed fonts made CID-keyed.
4. **EF-4, the public API and layout:** `FontFace`, `FontFamily.Create`, fallbacks, missing faces made, NFC, CJK line breaking; the messages, the PublicAPI files, and the API review.
5. **EF-5, templates and the designer:** fonts as assets, the `fonts` list, the schema, the checks and the generator; the designer's font list, the system's fonts, adding a font from a file, and fallbacks.
6. **EF-6, docs and samples:** D14.

### The owner's answers

Owner, 2026-12-25: "Accept all five".

1. **Fonts for the tests, the samples and the demo:** Noto Sans and a subset of Noto Sans SC under the OFL in the tests; Noto Sans shipped with the demo and the samples, with the OFL in `THIRD-PARTY-NOTICES.txt`. *Open, for EF-6:* their Chinese text needs a CJK face too, which the question didn't name; recommended, the tests' subset of Noto Sans SC, shipped the same way.
2. **A family without bold or italic faces:** they're made from the regular face, bold by stroking and italic by slanting.
3. **Fallback families:** in this stage, `WithFallback`.
4. **The designer's system fonts:** in this stage, as EF-5, found by the designer; the library loads fonts from files, streams and bytes only.
5. **`PrintContent.FromText` in other scripts:** not in this stage. It changes the core's API, and needs a decision of its own.

## Consequences

- **Documents print in Latin, Greek, Cyrillic and CJK scripts,** in any TrueType or OpenType font whose licence allows embedding. Code written for stage 2 doesn't change, nor do its PDFs.
- **The shared PDF writer gains Type0 fonts,** unused by `Latiprimere.Ipp`, whose output stays the same.
- **The template format gains fonts,** at version 1, which a template saved by an earlier preview still reads.
- **The designer reads the system's font folders,** which it didn't before, in the background, so a slow or large folder doesn't hold the app up.
- **The packages ship no font;** the demo and the samples ship Noto Sans, under the OFL.
- **PDF/A becomes possible,** as every font in such a document can be embedded, but isn't part of this stage.
- **Questions for the lawyer,** on the owner's private list: embedding the subsets of users' fonts in PDFs by their `fsType`; templates carrying whole font files, the system's fonts among them, passed on to others; and the Noto fonts shipped with the demo and the samples, and a subset of one in the tests.
- **Risks:**
  - **fonts that break the rules** in ways the specification doesn't cover. The tests use real fonts as well as built ones, and the guide names the formats refused;
  - **CFF subsetting,** the largest part, which has its own work package, so it can be shown alone;
  - **text in scripts this stage doesn't support,** which prints wrongly rather than throwing. The guide says which scripts are supported, and complex scripts stay out unless asked for (ADR 0053);
  - **a larger stage than ADR 0053's 2–3 weeks,** with CFF's subroutines and the designer added.

## What building found: EF-1, reading fonts, 2026-12-25

Built, for the owner to review (owner: "Start EF-1"), with these choices made while building:

- **`OpenTypeFont`, internal,** reads a face from a file's bytes and an index, and implements `IDocumentFont` with glyph indexes as its codes. `FontDirectory` reads the signature, collections and the table directory; `CharacterMap`, `FontNames`, `GposKerning`, `KernTableKerning` and `TrueTypeGlyphs` read their tables; every read goes through `FontTable`, which checks it against its table's bounds.
- **Which damage refuses a font:** a damaged or missing table it needs (`head`, `hhea`, `hmtx`, `maxp`, `cmap`, and `loca` for TrueType), or one it reads (`OS/2`, as the licence is in it, `post` and `name`), refuses it, naming the table. A damaged GPOS subtable is left out and the rest kept; a damaged `kern` table, or GPOS's lists, cost only the kerning. A glyph whose location runs backwards or past `glyf` is taken as empty, as other readers do. Only the tables read are checked, so a damaged digital signature doesn't refuse a sound font.
- **The licence is read, not enforced, when a face is read.** `GetEmbeddingRefusal()` gives the reason a face may not be embedded, naming it; EF-4's `FontFace` refuses with it, and the designer (EF-5) can still list the face greyed with that reason, as D10 has it.
- **The `kern` feature's lookups are taken from every script's default language system together** (D5), as the reader doesn't know the text's script; a pair lookup only kerns the glyphs it lists. Within a lookup, a class-based subtable whose value for a pair is 0 lets the next subtable try, as fonts split class kerning over several.
- **Lengths that overflow are worked round:** format 4's 16-bit length, and a `kern` subtable's, overflow in large fonts, so format 4's arrays are checked against the `cmap` table's end, and a `kern` subtable's pairs are counted from its `nPairs`.
- **The underline:** `post` gives its top, so its centre, which `IDocumentFont` wants, is half its thickness below. Without `post`, Helvetica's underline.
- **Heights without OS/2 version 2:** a TrueType font's cap height and x-height come from its H and x outlines; a CFF font's take 0.7 and 0.5 of its ascender until EF-3 reads CFF outlines.
- **Code points:** `IDocumentFont.TryEncode` takes a `Rune`; the shaper decodes the text by code point, and refuses or replaces a surrogate without its other half as the character it is. `TextStyle.MissingCharacter` stays a `char`, and a surrogate given as one is refused, naming it. The standard fonts' PDFs don't change.
- **The limits (D12):** a file of at most 64 MB, and names of at most 256 characters. The limits on composite glyphs and CFF subroutines come with EF-2 and EF-3, which read them.
- **Tested** with fonts built by `TestFontBuilder` in the tests: both character map formats, collections, every `fsType`, names, metrics, both GPOS formats through extensions, the `kern` table, each refused format, every length a font can be cut short at, and 3,500 fonts with bytes changed at random, each read or refused with an `ArgumentException`, and never throwing once read.
- **Tried on Windows's own fonts,** in a test that reads every font installed on the computer it runs on: 378 faces read here, and 11 refused, every one a symbol font without a Unicode character map (Wingdings, Webdings, Marlett, Symbol, ZebraBarcode and others), as D1 says. Thirteen faces, Arial, Times, Segoe UI, Calibri, Consolas, Malgun Gothic, a ROG CFF font, and faces of the Microsoft YaHei, MS Gothic and SimSun collections among them, gave the same glyph for each of 43 Latin, Greek, Cyrillic and CJK characters as WPF's `GlyphTypeface`, the same widths, cap heights, x-heights and licences. Their GPOS kerning was what WPF's shaping sets, for every pair of Latin letters in Arial (55) and Segoe UI (303). Segoe UI's old `kern` table differs from its GPOS in 225 of those pairs, so GPOS first, as D5 has it, is right.
- **Found for later:** `TextLayout.Ellipsize` drops trailing spaces by comparing codes with a space, right only for the standard fonts, whose codes are bytes: EF-4 compares characters. `TextDrawer` still draws only the standard fonts: EF-2.

## What building found: EF-2, TrueType in the PDF, 2026-12-25

Built, for the owner to review (owner: "Start EF-2"), with these choices made while building:

- **The writer hands out the codes,** not the font: `IPdfEmbeddedFont` gives a face's names, metrics, widths and program, and `PdfDocumentWriter` gives each glyph its code as a document first uses it, code 0 its missing glyph. So one face, read once, can be written in several documents at once, each with its own subset. `OpenTypeFont` implements it; the same instance is the same PDF font throughout a document.
- **The PDF** is as D3 has it: a Type0 font with `Identity-H` encoding, a `CIDFontType2` with `CIDToGIDMap /Identity`, its `W` array one run of every code's width, a descriptor (symbolic; fixed pitch and italic from the font; the stems' width estimated from its weight, as fonts don't record it), the subset in `FontFile2`, and a `ToUnicode` CMap mapping each code to the first character it showed, in UTF-16, so a character beyond the BMP copies whole. The subset's tag is six letters from a hash of its glyphs and its font's name: the same subset has the same tag, so the same document gives the same bytes.
- **A subset keeps an empty `cmap`**, in place of none (D4): a CID font doesn't need one, but strict readers look for one, and the reader can then read every subset back, as D13 asks. It's 36 bytes. Otherwise D4's tables: `glyf` and `loca`, short or long as the outlines' size needs; `hmtx`, `hhea`, `maxp` and `head` to match, with every checksum worked out again; `post` as format 3; `cvt `, `fpgm`, `prep` and `name` kept.
- **A font that may not be subset** (`fsType` 0x0100) is embedded whole: every table of its face, as a font file of its own when it came from a collection, its digital signature left out as it signed the file it came from; its codes mapped to its glyphs by a `CIDToGIDMap` stream; no subset tag. It renders pixel for pixel as its subset does.
- **Composite glyphs are checked** (D12) the first time they're asked about: nested at most 16 deep, with no cycle, made of glyphs the font has, each usable; and a simple glyph's points must fit its data. A glyph that fails is one the font can't show, so `TryEncode` says so and its character is refused or replaced as a missing one, rather than the PDF failing as it's written.
- **Justified text in an embedded font** widens each space through `TJ`'s adjustments, `Tw` acting only on one-byte codes (D7); letter spacing stays `Tc`, which acts on every glyph. The standard fonts' text is drawn as before.
- **`TextFragment` carries its characters** beside its codes, for the `ToUnicode` map, for counting spaces, and for the ellipsis, which now drops trailing spaces by their characters: EF-1's note for EF-4, done here as the fragment had to change anyway.
- **For the tests, until EF-4,** an internal `FontFamily` constructor makes a family from read faces, a missing one taken from the regular; EF-4's `FontFamily.Create` replaces it. `Latiprimere.Rendering.Pdfium` lets `Latiprimere.Documents.Tests` see its internals, for PDFium's lock, as every PDFium call in a process must hold it, so the tests can read text back through PDFium's text API.
- **Noto Sans Regular and Bold** are in `tests/Latiprimere.Documents.Tests/Fonts/Files`, unchanged, with the OFL's text and where they came from, for the tests only.
- **Tested:** subsets read back with each glyph's width and outline; the checksums; the hints kept; composites of composites renumbered; long `loca`; whole fonts, from a collection too; cycles, depth and damaged glyphs refused as missing; and the robustness tests now subset every font they read, the installed ones included, and read the subset back. Through PDFium: Latin, Greek and Cyrillic text with composite accented letters read back; ink where the widths put it; bold a font of its own; the tags; justified lines ending at the edge; kerning and letter spacing where they were measured; U+1D400 copied whole; one face in two documents at once; and a whole font the same pixels as its subset. 544 Documents tests pass on .NET 10 and 11, the designer's 388, and `Latiprimere.Ipp`'s 304 PDF tests, its pinned hashes among them.
- **The standard fonts' PDFs are unchanged:** four documents, plain, justified, ellipsized and in all five standard families, written by the last commit's code and by this one, are the same bytes.
- **Found:** PDFium leaves out of its text a line whose box has no area, as one glyph of a single point has; the test fonts' glyphs are such points, so a test that reads their text back draws two. Not this writer's: its own glyphs and Noto's read back alone.

## What building found: EF-3, CFF, 2026-12-25

Built, for the owner to review (owner: "Start EF-3"), with these choices made while building:

- **The CFF reader** reads the header, the Name, Top DICT, String and Global Subr INDEXes, the CharStrings, and the private dictionaries: one for a name-keyed font, or one for each font dictionary of a CID-keyed font's FDArray, chosen for each glyph by FDSelect, format 0 or 3, each with its local subroutines. Only Type 2 charstrings are read, as OpenType has no others. CFF2 is still refused (EF-1).
- **Each glyph's charstring is run** the first time it's asked about, as a renderer would, to check it can be drawn and to find its outline's bounds. The answer is kept, safely from several threads. A charstring that can't be drawn is a glyph the font can't show, as a damaged TrueType glyph is (EF-2), so its character is missing, never a failed PDF.
- **D12's limits on charstrings,** with one added: an operand stack of 48, subroutines nested at most 10 deep, and **at most 100,000 steps** in a glyph. Subroutines that call each other many times without going deeper would otherwise make one glyph run for minutes. A subroutine the font hasn't got, an operator without its operands, a reserved operator, CFF2's `blend` and `vsindex`, and division by zero are refused too.
- **Two operators are refused,** so a glyph using them is missing:
  - `endchar`'s accented-character form, from Type 1's `seac`, names its glyphs by Standard Encoding, which a CID-keyed font, as every subset is, can't. Fonts made since the 1990s don't use it.
  - `random` makes a charstring's subroutines impossible to know before it runs. No font we know uses it.
- **Heights without OS/2 version 2** now come from the tops of a CFF font's H and x outlines too, as they do for TrueType, rather than 0.7 and 0.5 of the ascender (EF-1). The bounds take the curves' control points, so may be a little larger than the ink. Nothing else uses them.
- **Subsets are CID-keyed,** `Adobe-Identity-0`, a name-keyed font made CID-keyed with one font dictionary, as D4 has it, and glyph *n* of the subset is CID *n*, the code the PDF shows it by. So the PDF needs no `CIDToGIDMap`, which a `CIDFontType0` doesn't have. The font dictionaries the glyphs use are kept, renumbered in the order first used, each with its Private DICT and local subroutines. The Top DICT keeps the font's matrix and bounding box; its other entries, such as the font's notice and weight, are left out, as a PDF takes them from the descriptor.
- **Subroutines are emptied, not renumbered,** a deviation from D4: one no kept glyph calls becomes a lone `return`, one byte, so every subroutine keeps its number and bias, and the charstrings are copied as the font has them, never rewritten. It costs a few bytes for each subroutine left out (Noto Sans SC's subset of 38 glyphs is 6.5 KB). Rewriting charstrings to renumber them would be a second interpreter's worth of code to get wrong.
- **A glyph that can't be drawn is written empty** in a subset, a lone `endchar`, so no reader ever runs its charstring.
- **A CFF font that may not be subset** is written whole: every glyph, font dictionary and subroutine, in the font's order. The glyphs used have their codes as CIDs, and the rest the CIDs after them, so, as with a subset, no `CIDToGIDMap` is needed. No subset tag. It renders pixel for pixel as its subset does.
- **The test subset of Noto Sans SC** is made by `tools/test-fonts/make-test-fonts.py`, which checks the downloaded font's SHA-256 and uses fontTools, pinned in `requirements.txt`. The subset holds Basic Latin, Latin-1, CJK punctuation, kana, full-width forms, the ideographs from U+4E00 to U+4FFF, and those of the tests' sentences: 1,080 glyphs, 151,796 bytes, CID-keyed with seven font dictionaries. Its layout tables are left out, as the reader reads no GSUB and Noto Sans SC has no kerning. The tests never run Python.
- **Tested:** `TestCffBuilder` writes name-keyed and CID-keyed CFF tables with global and local subroutines. The tests cover:
  - bounds through subroutines;
  - hint masks, which take a byte for each eight stems;
  - a width before the first move;
  - arithmetic;
  - twelve kinds of charstring that can't be drawn;
  - every glyph of the Noto Sans SC subset;
  - subsets read back, each glyph with the same charstring and bounds, with only the subroutines called kept, only the font dictionaries used, and the ROS and charset as above;
  - whole fonts, and the same bytes from the same glyphs;
  - in the robustness tests, a rich CFF font cut at every length and changed at random, Noto Sans SC's CFF table changed at random 400 times, and every CFF font read subset and read back.

  Through PDFium:
  - Chinese and Japanese text read back;
  - a `CIDFontType0` with its CFF in `FontFile3`;
  - ideographs a whole em apart;
  - a whole font the same pixels as its subset;
  - Latin and Chinese in one paragraph, each font embedded once.

  583 Documents tests pass on .NET 10 and 11, the designer's 388, and `Latiprimere.Ipp`'s 304 PDF tests.
- **Checked apart from the tests:** fontTools reads three subsets, of Noto Sans SC, of Noto Sans SC written whole, and of a name-keyed Windows font (`ROGFonts-Regular.otf`), and draws every glyph with the same outline as the original font. PDFium renders text in both fonts as they should look. The standard fonts' four PDFs are still the same bytes as the last commit's.

## What building found: EF-4, the public API and layout, 2026-12-25

Built, for the owner to review (owner: "Start EF-4"), with these choices made while building:

- **`FontFace`** as D8 has it: `FromFile`, `FromStream` and `FromBytes`, each with an optional face number, and `Name`. It also has `Index`, the face's number. A stream is read from its position to its end, at most 64 MB, and isn't disposed. A face whose licence forbids embedding is refused here, with EF-1's message. Two faces are equal when they're the same face of files whose SHA-256 is the same.
- **`FontFamily` gives its faces as `Regular`, `Bold`, `Italic` and `BoldItalic`,** each `null` for a standard family or for a face not given, in place of D8's `Faces` list. Four named properties say which face is which, as a list of four couldn't. Also `IsEmbedded` and `Fallbacks`. Equality is the name, each face given, and the fallbacks in order, so a family whose bold was made differs from one given a bold face.
- **The standard families now hold their four fonts** as an embedded family does, so finding a style's font is the same for both. They're otherwise unchanged, and so are their PDFs.
- **Made faces** (question 2), settled against PDFium beside Noto Sans's own bold:
  - Bold strokes the outline in the text's colour with a line **a thirtieth of the size** wide, text rendering mode 2, and **widens each advance by the stroke**, through `Tc`, so emboldened letters don't touch. It looks close to Noto Sans Bold, a little wider.
  - Italic slants **12°** through the text matrix, which leaves advances as they are.
  - Bold italic is the bold face slanted if there is one, else the italic face emboldened, else the regular face both.
  - Each is drawn in the font it's made from, so a family with only a regular face embeds one font for all four.
- **Fallbacks** (question 3): `WithFallback` replaces any fallbacks a family had, so a family's fallbacks are one list, not built up call by call. Each character is set in the first font that has it: the family's face for the text's bold and italic, then each fallback's face for the same. A fallback's own fallbacks aren't followed. A standard family can have fallbacks, and with them is no longer equal to the standard one. Kerning applies only between two characters in the same font. A fragment of a line ends where the font changes, as it does where the style changes.
- **A character no font has** keeps the standard fonts' message when one standard font was tried, so stage 2's messages don't change. Otherwise a new message names every font tried and suggests `WithFallback` or `TextStyle.MissingCharacter`. The missing character is looked for in the fallbacks too.
- **Composition, narrower than D6:** only a letter followed by combining marks is put into Normalization Form C. Form C also changes some characters on their own: CJK compatibility ideographs become unified ideographs, which look different in Japanese, and the Angstrom sign becomes Å. Composing only letters with their marks prints those as written, as browsers do. A surrogate without its other half leaves its letter uncomposed, and is refused or replaced as before.
- **CJK line breaks** (D7) follow UAX #14's ideographic class in a few rules, in `LineBreaking`. A line may break between two characters when one of them is an ideograph, kana or full-width form, or the first is wide closing punctuation, or the second wide opening punctuation. It may never break before closing punctuation, small kana and the marks that follow a syllable, nor after opening punctuation. Latin text has none of those characters, so it breaks where it did. Hangul isn't counted as ideographic, so Korean breaks at its spaces.
- **Found:** justified Chinese and Japanese lines don't fill the width, as they have no spaces to widen and D7 widens only spaces. Spreading the room between every character, as CJK typesetting does, would be a change of its own. The guide (EF-6) says so.
- **Tested:**
  - faces from files, streams and bytes, collections, each licence flag, a stream over the limit refused without being read whole, and equality;
  - families with every combination of faces given and made, made bold's advances, equality by name, face and fallbacks, and the standard families unchanged;
  - fallbacks in Latin and Chinese, in the fallback's bold face, from a standard family, not followed twice, the message naming every font, the missing character from a fallback, and no kerning across fonts;
  - composition, the characters left as written, and lone surrogates;
  - 24 pairs of characters, Chinese broken between ideographs, the full stop and brackets kept with their ideographs, a syllable with a small kana kept whole, and Latin text beside Chinese.

  Through PDFium:
  - made bold read back, with its stroke and spacing, about a third more ink, and each character wider by its stroke;
  - made italic leaning 12°;
  - one embedded font for the four styles.

  653 Documents tests pass on .NET 10 and 11, the designer's 388, and `Latiprimere.Ipp`'s 304 PDF tests. The standard fonts' four PDFs are still the same bytes as the last commit's.
- **The API review** is in [api-review-embedded-fonts.md](../api-review-embedded-fonts.md), as an addendum to the Documents review, with the questions this package leaves open.

## The API review's decisions, 2026-12-25

The owner accepted the [API review](../api-review-embedded-fonts.md)'s five recommendations (owner: "Accept all five"), built the same day:

1. **`FontFamily`'s faces stay four properties,** `Regular`, `Bold`, `Italic` and `BoldItalic`, in place of D8's `Faces`.
2. **`WithFallback` is renamed `WithFallbacks`,** as it sets `Fallbacks`, replacing any there were.
3. **`FontFace.FromStreamAsync`** reads a stream without blocking, as `DocumentTemplate.LoadAsync` does.
4. **`FontFamily.Create` refuses the five standard families' names,** in any case, so code and templates (D9) agree.
5. **What a face says about itself,** such as its family name and whether it's bold, is added with EF-5, when the designer needs it.

Tested: the async read, its limit and cancellation, and the refused names; 661 Documents tests pass on .NET 10 and 11, the designer's 388, and `Latiprimere.Ipp`'s 304 PDF tests.

## What building found: EF-5, templates and the designer, 2026-12-25

Built, for the owner to review (owner: "Start EF-5"), with these choices made while building:

- **Templates, as D9 has them, with these details:**
  - Each font's file is an asset named by its SHA-256 and `.ttf` for TrueType outlines, `.otf` for CFF, or `.ttc` for any collection; no `.otc`. Fonts are compressed in the ZIP, where images aren't.
  - **No new size limit.** A face is at most 64 MB (EF-1), and the template as a whole at most `DocumentTemplateLimits.MaxSize`, 64 MB too, which covers its fonts.
  - The document is written twice, the first time to find the families its styles use, so the list comes before the styles that name them. Fallbacks used only as fallbacks are listed too.
  - **A standard family with fallbacks is listed by its standard name,** with its fallbacks and no faces, which D9 didn't allow. It's how `Helvetica.WithFallbacks(…)` can be saved, and the rule stays one family to a name. A style that names no family has the default, Helvetica as it is; one naming `Helvetica` has the listed one, if there is one.
  - **Saving refuses two different families of one name** with `InvalidOperationException`, as `Save` can't name both: two Noto Sans with different faces, or Helvetica with a fallback beside a family that falls back to Helvetica as it is.
  - **Refused when loaded,** each with where it is: a family named in a style or a fallback that isn't there; a name listed twice; a standard family given faces; a family without a regular face; a missing asset; a face number the file hasn't; a font that can't be read or whose licence forbids embedding; fallbacks that come round to the family again; and an image named as a font, or the other way round.
  - The schema has the `fonts` list, with assets' names checked by pattern, and `family` is now any name. The source generator checks paths only, so it needed nothing; a test shows it reads a template with fonts.
- **The designer, as D10 has it, with these details:**
  - **The computer's faces are grouped by their family name,** name 1, not the typographic family, name 16, which D10 said. Name 1's families have at most the four styles a `FontFamily` has, so each weight, such as Segoe UI Semibold, is a family of its own that can be chosen, as Word lists them.
  - Families named like a standard one, such as macOS's Helvetica, are left out, as the list has the standard one.
  - A family is greyed only when none of its faces may be embedded. A bold or italic face that may not be is left out, and made from the regular face.
  - **One family to a name in a document, kept by changing a family everywhere:** a fallback set, or a face added, changes the family in every style that has it and every family that falls back to it. A family on the computer of a name the document has already is the document's.
  - **Add font from file…** puts the file's faces into the document's family of their name, by the style each says it is, so a regular and a bold file added one after the other make one family. A bold file added first stands for the regular face until a regular one is added. A collection's faces in other families than its first's are left out.
  - **Fallback font** chooses one family, or none; it replaces any fallbacks the family had. A family given several in code shows its first.
  - The list names each family in the computer's face of that name; an embedded family the computer hasn't is named in the panel's face.
  - **The search:** 231 families in under half a second on this machine, in the background, from the folders D10 names. A file that can't be read, or isn't a font a document can use, is left out.
- **The API review's decision 5:** nothing public was needed. The designer reads a face's names, style and licence through the library's internals, which it can see.
- **Tested:**
  - templates: faces and families round-tripped, a collection's face, Helvetica with a fallback and as it is, each refusal above, saved the same each time, and the schema;
  - the generator: a template with fonts;
  - the designer: the folders searched, faces grouped and weighed, the four faces chosen, restricted ones, families changed everywhere, the list's order, fonts added from files, fallbacks set and taken away, a later search winning, and, headless, a forbidden font greyed with why, a chosen one embedded, and **Add font from file…** for a font but not a fallback.

  685 Documents tests pass on .NET 10 and 11, the designer's 406, the generator's 48, and `Latiprimere.Ipp`'s 304 PDF tests; the standard fonts' PDFs are still the same bytes.

## What building found: EF-6, docs and samples, 2026-12-25

Built, for the owner to review (owner: "Start EF-6", accepting the Noto Sans SC subset for the samples' Chinese, which closes question 1's open part):

- **The samples' fonts are in `samples/Fonts`:** Noto Sans Regular and Bold, and the Noto Sans SC subset, with both OFL texts and a README saying where each came from and that the samples' MIT-0 licence doesn't cover them. The Examples sample copies them beside its build; the demo carries them inside its executable, as resources, so a published copy needs no files beside it.
- **One subset, in two places.** `tools/test-fonts` now subsets Noto Sans SC to the samples' Chinese sentence too, 1,100 glyphs where it was 1,080, and writes the same file to the tests' fonts and the samples'. The tests' Noto Sans files are copied into `samples/Fonts`, about 1.4 MB twice in the repository, rather than the samples reaching into `tests/`, which a reader copying a sample wouldn't have.
- **The OFL's text is in the demo's `THIRD-PARTY-NOTICES.txt`,** which ships with every published copy, with both fonts' copyright lines, not in the repository's root one, which lists what the packages carry: no package carries a font.
- **The thank-you note,** in English, Greek, Russian and Chinese, is in `MakingDocuments.cs`, written with the other documents by the sample's `documents` command and tested, and is the demo's fourth document sample, which also opens in the demo's designer. Its headings show a real bold face, a bold made for the Chinese, and an italic made from the regular face. D14 named Greek, Cyrillic and Chinese; Japanese is left to the tests.
- **The guides:** "Making documents"'s "Fonts and characters", rewritten, with the standard fonts, your own, faces made, fallbacks, scripts, untrusted fonts and licences, and what isn't supported, justified CJK lines among it (EF-4's finding); the template format's `fonts`, its assets and `family`; the templates guide's limits; and "Designing documents"'s fonts. The API reference is generated again, with `FontFace`.
- **The Native AOT check** has a scenario of its own, `ipp.submission.embedded-fonts`: a document in Greek, Russian and Chinese in Noto Sans and the Noto Sans SC subset, read, subset, written and sent byte for byte to the scripted printer, and saved as a template carrying its fonts and loaded again to the same PDF. The harness copies the samples' fonts into its `Data/Fonts`. Published with Native AOT on Windows, with no trimming or AOT warning, it passes natively, as does `ipp.submission.built-document`.
- **Tested:** every suite passes: 685 Documents tests on .NET 10 and 11, the designer's 406, the generator's 48, `Latiprimere.Ipp`'s 304 PDF tests, the Examples' 15 and the demo's 391; the new scenario on .NET 10 and 11; and the standard fonts' PDFs are still the same bytes.

## What the review found, 2026-12-25

The owner's code review of the branch (owner: "Let's review the changes made in the branch") found six problems, all fixed (owner: "Fix all six"), each with tests that fail without the fix:

- **Kerning that could hang a font's reading (D12).** GPOS offsets can all point at the same few bytes, so 30,000 lookup indexes naming one lookup of 30,000 subtables of 30,000 pair sets took about 10^13 steps. A lookup named twice, and a subtable listed twice in one lookup, are now read once, and a font with more than 256 kerning subtables, 262,144 pair sets, or 262,144 script and feature list entries has no kerning; the installed fonts' largest have 65 subtables and 3,501 pair sets. A `kern` table of more than 256 subtables has none either, as each pair tries them all.
- **CFF ranges out of order (D12).** FDSelect format 3's ranges must start at glyph 0 and rise, as CFF requires; out of order, each could cover the whole font again, about 2 × 10^9 steps. A font whose ranges don't is refused.
- **Fallback chains that could run the stack out (D8, D9).** A template's families each falling back to the next were made recursively, a frame each, and comparing or saving such families recursed too, so a long chain ended the process. A family now has at most 32 fallbacks, going at most 8 families deep: `WithFallbacks` throws `ArgumentException` beyond them, and a template is refused, naming the family. A template's families count towards `MaxElements`.
- **A collection read again for each face (D9).** Every face hashed its whole file, and a collection's header can list thousands of faces of one directory. A template's face now takes its SHA-256 from its asset's name, checked when unpacked, and the designer hashes a picked file once; and a template's families may use at most `DocumentTemplateLimits.MaxFontFaces` faces, 256 by default, a new public limit.
- **An ellipsis in the wrong font (D8).** A line cut with an ellipsis put the ellipsis's code, from its last fragment's font, into the last part left, which with fallbacks could be in another font, drawing another glyph. It joins a part only in the same font and style now.
- **A fallback in the designer that came round again (D10).** **Fallback font** left out only the family itself, so a family could be given one that falls back to it, which a template can't hold: saving then threw. Families that fall back to it, at any depth, are left out of the list too.

**Tested:** 710 Documents tests on .NET 10 and 11, the designer's 407 on .NET 10 and 11, the generator's 96, `Latiprimere.Ipp`'s 608 PDF tests, and the Examples' and the demo's all pass. One designer test that the change doesn't touch, `PlacingTests.GivenElementsWhenAskedWhatStaysPutThenPlacedItemsKeepTheirOppositeEdgeAndOthersTheirAlignment`, failed on .NET 10 in two runs of five, and passed in the others.
