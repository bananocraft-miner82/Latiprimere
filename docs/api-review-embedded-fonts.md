# API review of embedded fonts in Latiprimere.Documents

> Status: **Decided** (owner, 2026-12-25: "Accept all five"), and built, with EF-4 of documents stage 2b ([ADR 0089](decisions/0089-embedded-truetype-and-opentype-fonts.md), D8), as an addendum to the [Documents review](api-review-documents.md).

## Why now

Everything here is in `PublicAPI.Unshipped.txt`, and `Latiprimere.Documents` is a preview with no users, so it can all still change freely. After 1.0, a rename waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)). EF-5 puts family names in the template format, which is a second contract.

## What it adds

| Type | Members |
|---|---|
| `FontFace`, new | `FromFile(path, index = 0)`, `FromStream(stream, index = 0)`, `FromBytes(bytes, index = 0)`; `Name`, `Index`; equality by the file's SHA-256 and the face's number; `ToString()` gives `Name` |
| `FontFamily`, added to | `Create(name, regular, bold = null, italic = null, boldItalic = null)`; `IsEmbedded`; `Regular`, `Bold`, `Italic`, `BoldItalic`, each `null` for a standard family or a face not given; `Fallbacks`; `WithFallback(params FontFamily[])` |

Nothing else changes. `HasStyles`, the five standard families, `TextStyle.WithFamily` and their PDFs are as they were. `IDocumentFont` stays internal.

## Overall

The shape holds. Checked and fine as they are:

- **A face is read when it's made,** so a damaged font or one whose licence forbids embedding is refused where the caller loads it, not when a document is written.
- **A face keeps its file's bytes,** so documents can be written later and more than once, from any thread. A 64 MB limit stops a stream from filling memory.
- **Families are values,** immutable and compared by name, faces and fallbacks, as `TextStyle` compares them, so two styles built from separately loaded copies of one font are equal.
- **The library never looks for fonts by name** on the system (question 4 of ADR 0089). An application loads the files it means to use, which behaves the same on a server and in a container.
- **Streams aren't disposed,** as `PrintContent` and `DocumentTemplate.Load` leave theirs open.

## Decisions

| # | Question | Decided | Breaking? |
|---|---|---|---|
| 1 | Faces as four properties, not a list | A: four properties, as built | No, unreleased |
| 2 | `WithFallback` or `WithFallbacks` | B: `WithFallbacks`, matching `Fallbacks` | Yes, unreleased |
| 3 | Reading a face without blocking | A: `FromStreamAsync`, built | No, an addition |
| 4 | An embedded family named like a standard one | A: refused by `Create` | No, unreleased |
| 5 | What a face says about itself | B: added with EF-5, when the designer needs it | No, additions |

### 1. Faces as four properties, not a list

D8 had `Faces` give a family's faces. As built, `FontFamily` has `Regular`, `Bold`, `Italic` and `BoldItalic`, each `null` where no face was given and one is made.

- **Option A, recommended:** four properties. Each says which face it is, and `null` says the face is made, which a list of four would leave to its order.
- **Option B:** `IReadOnlyList<FontFace?> Faces`, regular, bold, italic and bold italic, as D8 had it.

### 2. `WithFallback` or `WithFallbacks`

`WithFallback(params FontFamily[])` replaces any fallbacks a family has, so a family's fallbacks are one list.

- **Option A:** keep `WithFallback`, as D8 named it.
- **Option B, recommended:** rename it `WithFallbacks`. It sets `Fallbacks`, as `TextStyle.WithFamily` sets `Family`, and the plural says it takes a list and replaces the one there was.
- **Option C:** `WithFallback(FontFamily)` adding one to the end, so fallbacks build up call by call. Removing one then needs another method.

### 3. Reading a face without blocking

`Document.WritePdfAsync` and `DocumentTemplate.LoadAsync` exist so a server needn't block a thread on a stream. `FontFace.FromStream` reads synchronously.

- **Option A, recommended:** add `FromStreamAsync(stream, index = 0, cancellationToken = default)`, for fonts read from a network or blob store. `FromFile` stays synchronous, as a local file is read quickly.
- **Option B:** leave it synchronous, as fonts are usually loaded once at start-up.

### 4. An embedded family named like a standard one

`FontFamily.Create("Helvetica", …)` is allowed today, and its family isn't equal to `FontFamily.Helvetica`. A template names a family by its name, and D9 says a template's names can't be a standard family's, so such a family couldn't be saved in one.

- **Option A, recommended:** `Create` refuses the five standard names with `ArgumentException`, so code and templates agree, and the refusal comes when the family is made rather than when it's saved.
- **Option B:** allow it in code, and refuse it only in templates.

### 5. What a face says about itself

The designer (EF-5) groups the system's fonts into families by their typographic family name and style, read from each face's name and OS/2 tables. The designer can't see the library's internals.

- **Option A:** add `FamilyName`, `StyleName`, `IsBold` and `IsItalic` to `FontFace` now.
- **Option B, recommended:** add what the designer needs with EF-5, as additions, so only members something uses are added.

**Recommendation:** 1A, 2B, 3A, 4A and 5B. **Decided:** as recommended (owner: "Accept all five"), and built:

- **1:** `Regular`, `Bold`, `Italic` and `BoldItalic` stay.
- **2:** `WithFallback` is now `WithFallbacks`, in the code, its message and the changelog.
- **3:** `FontFace.FromStreamAsync(stream, index, cancellationToken)` reads a stream without blocking, with the same 64 MB limit, leaving it open.
- **4:** `FontFamily.Create` refuses Helvetica, Times, Courier, Symbol and ZapfDingbats, in any case, with an `ArgumentException` naming the name. A name that only begins like one, such as `Helvetica Neue`, is accepted.
- **5:** nothing now. EF-5 needed nothing public either: the designer reads a face's names, style and licence through the library's internals, which it can see.
