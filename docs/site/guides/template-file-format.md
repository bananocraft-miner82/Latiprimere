---
title: The template file format
description: What an .lpdt document template holds, its manifest and its document's JSON, and what an .lpdm model description holds, for tools that read or write them, with the JSON Schemas that check them.
sidebar:
  order: 8
---

An `.lpdt` file is a [document template](/docs/guides/document-templates/), as `Latiprimere.Documents` saves and loads it. This page describes format version 1, for tools that read or write templates without the library, such as an editor or a designer. To make templates in .NET, use `DocumentTemplate` rather than writing the files yourself.

## The file

A ZIP holding:

| Entry           | What it holds |
| --------------- | ------------- |
| `manifest.json` | The format's version, the model it's for, its culture and its page. |
| `document.json` | The document: its elements, styles, placeholders, repetitions and conditions. |
| `assets/`       | Its images and fonts, each named by the SHA-256 of its contents in lowercase hexadecimal, with `.png` or `.jpg` for an image and `.ttf`, `.otf` or `.ttc` for a font, so a file used many times is stored once. |

Nothing else may be in the ZIP. Its media type is `application/vnd.latiprimere.document-template+zip`.

Both JSON files are UTF-8. Their names are fixed in the format, not taken from the library's C# names. **Nothing unknown is ignored:** an entry, element, property or value that a release doesn't know makes it refuse the file, saying where, rather than print without it.

## manifest.json

```json
{
  "formatVersion": 1,
  "model": "Order",
  "culture": "en-GB",
  "savedBy": "Latiprimere.Documents 1.0.0",
  "page": {
    "size": { "name": "iso_a4_210x297mm", "displayName": "A4", "width": 210, "height": 297 },
    "landscape": false,
    "borderless": false,
    "margins": 28.346456692913385,
    "printerMargins": 0,
    "canPrintBorderless": true
  }
}
```

- **`formatVersion`:** 1. A release reads every version up to its own, and refuses a later one.
- **`model`:** the name of the model type the template is for, as its `DocumentModelContext` names it. Left out for a template with no model. A template loaded for a model checks this name against it.
- **`culture`:** the culture values are formatted in, such as `en-GB`; an empty string is the invariant culture.
- **`savedBy`:** what saved the file, for information only.
- **`page`:** the paper, by its IPP name, with its width and height in millimetres; whether it's landscape and borderless; the margins, and the printer's margins they were kept outside, as edges (below); and whether the printer could print borderless. With `"roll": true` the paper is a roll, whose pages are as long as what is on them: `height` is left out, or is 5080, the most a page may be in millimetres, and `landscape` can't be `true`. `roll` is left out for other paper.

## document.json

```json
{
  "$schema": "https://latiprimere.com/schemas/document-template-1.json",
  "title": "Packing slip",
  "author": "Corner Shop",
  "defaultTextStyle": { "size": 10 },
  "header": { "type": "text", "text": "Corner Shop" },
  "content": {
    "type": "panel",
    "spacing": "6mm",
    "items": [
      { "content": { "type": "text", "runs": [ { "text": "Packing slip " }, { "text": "{{Number}}", "style": { "bold": true } } ] } },
      {
        "content": {
          "type": "table",
          "columns": [ { "fixed": "30mm" }, { "relative": 1 }, "auto" ],
          "header": [ { "cells": [ { "content": { "type": "text", "text": "Item" } }, { "content": { "type": "text", "text": "Description" } }, { "content": { "type": "text", "text": "Quantity" } } ] } ],
          "rows": [ { "repeat": "Lines", "cells": [ { "content": { "type": "text", "text": "{{Sku}}" } }, { "content": { "type": "text", "text": "{{Product}}" } }, { "content": { "type": "text", "text": "{{Quantity}}" } } ] } ]
        }
      },
      { "content": { "type": "border", "when": "Note", "thickness": 0.5, "content": { "type": "text", "text": "{{Note}}", "style": { "italic": true } } } }
    ]
  },
  "footer": { "type": "text", "pageNumber": "Page {0} of {1}", "alignment": "center" }
}
```

`content` is required; `header` and `footer`, which go on every page, aren't. `title`, `author` and `subject` become the PDF's. `defaultTextStyle` is what every element's style starts from. `fonts`, below, lists the template's own fonts.

[`document-template-1.json`](https://latiprimere.com/schemas/document-template-1.json) is the JSON Schema for `document.json`, which the `$schema` property names, so an editor completes and checks the file as you type. The library's tests check every file it saves against it.

### Values

- **Lengths** are points, 1/72 inch, as a number, or text with a unit: `"15mm"`, `"1.5cm"`, `"0.5in"`, `"12pt"`.
- **Edges,** such as margins, padding and borders, are one length for all four sides, or an object of `left`, `top`, `right` and `bottom`, each 0 when left out.
- **Colours** are hexadecimal, `"#1F4E79"`, or three digits, `"#F80"`.
- **Widths** of a panel's items and a table's columns, as a column's `width`, are `"auto"`, as wide as the content; `{ "fixed": length }`; or `{ "relative": share }`, a share of what the others leave, only for a panel stacked horizontally, where an item's width is `{ "relative": 1 }` when left out. In a panel that flows, it's `"auto"` when left out.
- **Text styles** list only what they change: `family`, a standard font (`Helvetica`, `Times`, `Courier`, `Symbol` or `ZapfDingbats`) or a family in `fonts`, `size` in points, `bold`, `italic`, `color`, `underline`, `strikethrough`, `lineHeight` as a multiple of the size, `letterSpacing`, `kerning`, and `missingCharacter`, one character printed for those the font can't show.

Properties left out take their defaults, given in the schema, and the library leaves out every property at its default when it saves.

### Fonts

A template carries the fonts it's set in, other than the standard ones. `fonts` lists them, each family once, by the name styles give it:

```json
"fonts": [
  {
    "name": "Noto Sans",
    "regular": "assets/478c558ea716033cd60c03438f628dfa75694dcf6b5f6d505a2f05fd2b4f3823.ttf",
    "bold": "assets/1df075a380fc7cb898acf64c1f7b3b4dd780de3caa860178bf929de35817a913.ttf",
    "fallbacks": [ "Noto Sans SC" ]
  },
  { "name": "Noto Sans SC", "regular": "assets/1a4288e6dff9d6bca7900b55a5aa7ca4f56630092fe49817c59516e108c5b283.otf" },
  { "name": "Helvetica", "fallbacks": [ "Noto Sans SC" ] }
]
```

- **`name`:** the family's name, which a style's `family` and another family's `fallbacks` give.
- **`regular`,** required, and **`bold`, `italic` and `boldItalic`:** each face, as its font file in `assets/`, or, for a face of a collection other than its first, an object of the file and the face's number from 0, such as `{ "file": "assets/….ttc", "index": 2 }`. A face left out is made from the regular one: bold drawn thicker, italic slanted 12°.
- **`fallbacks`:** the families, by name, that the family takes the characters it hasn't from, in order. They're in `fonts` too, or standard, and don't come round to the family again. A family can have 32, and their own fallbacks, and theirs in turn, can go 8 families deep.

A standard family with fallbacks is listed by its standard name, with its `fallbacks` and no faces; a style naming it has it with them. A style that names no family has the default, Helvetica as it is.

The fonts are read when the template is loaded, as untrusted, by the same checks as fonts loaded in code: one that's damaged, or whose licence doesn't allow embedding, is refused, saying where. `11.0.15-preview` and earlier can't read a template with fonts.

### Elements

Every element has a `type`, and may have `repeat`, `when` and `unless` (below).

| `type`             | Holds |
| ------------------ | ----- |
| `panel`            | `items`, each with its `content`, placed as `mode` says: `stackVertically`, the default, one under another; `stackHorizontally`, side by side, each with an optional `width`; `flowHorizontally`, along lines that wrap, or `flowVertically`, down columns, each with an optional `width`; or `absolute`, each at `x` and `y` with an optional `width` and `height`, or with `fill` over the whole panel, the last drawn on top. `spacing` is the space between items when stacked or flowing, and `lineSpacing` the space between a flow's lines or columns. A placement the mode doesn't use is refused. A size around the panel gives it a size. |
| `text`             | `runs`, each with `text` or `pageNumber` and an optional `style`; or one run's properties on the element itself. Also `alignment` (`left`, `center`, `right` or `justify`), `maxLines`, `ellipsis`, and `minimumLinesAtPageBreak`, 2 by default. |
| `spacer`           | Empty space of a `width` and `height`. |
| `pageBreak`        | Nothing: the next element starts a new page. |
| `image`            | `image`: an asset, `"assets/<sha-256>.png"`, or a placeholder naming bytes or a stream in the model, `"{{Logo}}"`; and `fit`: `contain`, `cover` or `stretch`. |
| `line`             | A line across its space: `direction` (`horizontal` or `vertical`), `thickness`, `color`, `style` (`solid`, `dashed` or `dotted`) and `cap` (`butt`, `round` or `square`). |
| `box`, `ellipse`   | A shape filling its space: `fill`, `stroke`, `strokeThickness` and `strokeStyle`; a box also has a `cornerRadius`. |
| `table`            | `columns`, each with a `width` and an optional `alignment` (`left`, `center` or `right`); `header`, `rows` and `footer`, each a list of rows; `cellPadding`; `alternateRowBackground`; `headerStyle` and `headerBackground`; and `lines`, with `outer`, `betweenRows`, `betweenColumns` and `underHeader`, each `true` or `false`, and the lines' `thickness` (0.5 points by default), `color` and `style`. A row has `cells`, each with its `content` and an optional `columnSpan` and `rowSpan`, and may have `repeat`, `when` and `unless`. |
| `barcode`          | `kind` (`code128`, `code39`, `ean13`, `ean8`, `upcA`, `interleaved2of5`, `qrCode`, `dataMatrix` or `pdf417`), `data`, and optionally `moduleWidth`, `height`, `showText`, `qrErrorCorrection` (`low`, `medium`, `quartile` or `high`), `pdf417ErrorCorrectionLevel` and `pdf417Columns`. |
| `padding`          | Space, `padding`, around its `content`. |
| `border`           | A border of a `thickness` on each side, and a `color`, around its `content`. |
| `background`       | A `color` behind its `content`. |
| `align`            | Its `content` aligned `horizontal`ly (`left`, `center` or `right`) and `vertical`ly (`top`, `middle` or `bottom`). |
| `size`             | Its `content` with a `width`, `height`, or their `min` and `max` forms, such as `minWidth`. |
| `keepTogether`     | Its `content`, moved to the next page whole rather than split. |
| `showOnce`         | Its `content`, shown on the first page only, as in a header. |
| `defaultTextStyle` | Its `content`, with a `style` that everything inside starts from. |

### Placeholders

In text, a barcode's `data` and an image's `image`, `{{` and `}}` mark a placeholder: a path into the model, with a .NET format after a colon.

- **`"{{ShipTo.Name}}"`** is a whole value; **`"Order {{Number}}"`** puts one within text.
- **`"{{Date:d MMMM yyyy}}"`** and **`"{{Total:C}}"`** format a value in the template's culture. A format is at most 64 characters.
- **`"{{{{"`** writes a literal `{{`.
- **`default`,** on a run or a barcode, is printed when the value is missing.

An image's placeholder must be the whole value. A missing value, where something along the path is null, prints nothing, or the `default`.

### Repetition and conditions

- **`"repeat": "Lines"`** on an element or a table's row makes one for each item of the collection at that path. Paths inside are relative to the item; `$root.` starts one from the model, and `$index` is the item's number, from 1. Repetitions may nest.
- **`"when": "Note"`** shows the element only when the value is `true`, not null, and not an empty string or collection; **`"unless"`** hides it then.

There are no comparisons, arithmetic or functions.

## Limits

A file is refused, saying why, beyond the limits the loader is given: by default 1,000 entries, 64 MiB unpacked, a file over 1 MiB expanding more than 1,000 times, JSON nested more than 64 deep, 100,000 elements, runs, rows, cells and font families, or 256 font faces. Entry names that would leave the archive are refused whatever the limits. [Templates from others](/docs/guides/document-templates/#templates-from-others) says how to change them.

## Model descriptions

An `.lpdm` file describes the models a `DocumentModelContext` gives, for a tool that designs templates without loading the application's code, such as [Latiprimere Designer](/docs/guides/designing-documents/). The build writes one for each context when the project sets `LatiprimereWriteDocumentModels`, as [Designing documents](/docs/guides/designing-documents/#describe-your-model-for-the-designer) says. It holds names and kinds only: no values and no code.

It's one UTF-8 JSON object, at most 4 MiB:

```json
{
  "$schema": "https://latiprimere.com/schemas/document-model-1.json",
  "formatVersion": 1,
  "context": "Shop.OrderModels",
  "models": [ "Order" ],
  "types": [
    {
      "name": "Order",
      "properties": [
        { "name": "Number", "kind": "value", "value": "text", "summary": "The order's number, such as SO-1042." },
        { "name": "Date", "kind": "value", "value": "date" },
        { "name": "ShipTo", "kind": "object", "type": "Address" },
        { "name": "Lines", "kind": "collection", "type": "OrderLine" },
        { "name": "Logo", "kind": "image" }
      ]
    },
    { "name": "Address", "properties": [ { "name": "Name", "kind": "value", "value": "text" } ] },
    { "name": "OrderLine", "properties": [ { "name": "Quantity", "kind": "value", "value": "number" } ] }
  ]
}
```

- **`formatVersion`:** 1. A reader refuses a version it doesn't know.
- **`context`:** the context's full name, which names the file.
- **`models`:** the models the context was given, each the name of one of the types. A template saved for one names it in its manifest's `model`.
- **`types`:** every type the models reach, each once, by the name `DocumentModelType.Name` gives, such as `Order`, `Box<Item>` or `Outer.Inner`.
- **A property** has a `name`, as a placeholder's path uses it, and a `kind`: `value`, `object`, `collection` or `image`. An object has the `type` it is, and a collection its items' `type`. A value has its sort, `value`: `text`, `number`, `date`, `time` or `boolean`, taken as `text` when left out. `summary` is the property's documentation summary as plain text, when the project generates documentation.

[`document-model-1.json`](https://latiprimere.com/schemas/document-model-1.json) is its JSON Schema. As with templates, a name the format doesn't know is refused rather than ignored. In .NET, `DocumentModelDescription.Read(stream)` reads one, checking every name it refers to, and refuses a file over 4 MiB, with more than 4,096 types or 4,096 properties in a type, or nested more than 8 deep.
