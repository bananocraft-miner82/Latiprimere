---
title: Designing documents
description: Design document templates by eye, in Latiprimere Designer or in your own Avalonia app with the designer control, placing your model's properties as placeholders, then save them as .lpdt, export them as PDF or print them.
sidebar:
  order: 8
---

A [document template](/docs/guides/document-templates/) can be written in code, or designed by eye. The visual designer shows the pages as they print and lets you insert, move and size what's on them. Your model's properties can be dragged onto the pages as placeholders, and the pages shown filled with sample data. What it saves is an ordinary `.lpdt` file, which your application loads and fills as any other.

The designer comes two ways:

- **Latiprimere Designer,** an app for Windows, Linux and macOS, for whoever designs the templates.
- **`Latiprimere.Documents.Designer`,** the same designer as an [Avalonia](https://avaloniaui.net/) control, for your own app, so its users can change their own templates.

The [demo app](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Demo) has a Designer page that hosts the control. Open the demo's samples there, then print what you design from a printer's Print tab.

## Latiprimere Designer

Each build of Latiprimere's main branch publishes the app for Windows, Linux and macOS, on x64 and Arm64. The builds are kept as the artifacts of the [designer workflow's runs](https://github.com/bananocraft-miner82/Latiprimere/actions/workflows/designer.yml). Each build carries the .NET runtime, so there's nothing to install. Its `README.txt` says how to start it on each system, as the builds aren't signed.

The File menu:

| Item | Does |
| ---- | ---- |
| New, Open…, Save, Save as… | Templates, as `.lpdt` files. A file given on the command line opens at start. |
| Export as PDF… | Writes the document as the pages show it: filled, or with its placeholders. |
| Print… (Ctrl+P) | Prints the document as the pages show it, to any printer Latiprimere finds, choosing the paper, copies and pages. |
| Open model description… | A `.lpdm` file describing your model, [written when you build](#describe-your-model-for-the-designer). |
| Open sample data… | A JSON object to fill the pages with, and to guess the model from when there's no description. |

The app asks before closing, or opening another template, with changes not saved.

## The designer

The designer has four parts:

- **The outline,** on the left, is the template as a tree: its header, content and footer, and every element in them.
- **The model panel,** under the outline, lists the model's properties.
- **The pages,** in the middle, are laid out by `Latiprimere.Documents` and drawn as they print.
- **The properties panel,** on the right, shows the chosen element's properties.

Choose an element by clicking it in the outline or on the pages. Its properties are on the right, and a change that couldn't print, such as a negative size, is refused as it's typed, saying why.

The toolbar works on the chosen element:

- **Insert** adds an element after the chosen one, or into it when it holds a list: text, an image, a barcode, a table, a line, a box or an ellipse, a space, a page break, or a column, row, layers or placed items to hold others.
- **Wrap in** puts the element inside a decoration: padding, a border, a background, a size, alignment, kept together on one page, shown once, or a text style for everything inside. **Unwrap** takes it out again.
- **Duplicate** (Ctrl+D), **Move up** (Alt+Up), **Move down** (Alt+Down) and **Delete** (Del) do what they say. Elements can also be dragged in the outline, or copied there by dragging with Ctrl (Cmd on macOS).
- **Header** and **Footer** add or remove the parts that go on every page.
- For a table: **Add a row**, **Add a column** and **Remove the last column**.

Undo (Ctrl+Z) and redo (Ctrl+Y or Ctrl+Shift+Z) keep 200 steps.

Right-click an element on the pages or in the outline, or press Shift+F10 or the Menu key, for a menu of the same commands for that element: **Insert before**, **Insert after** and **Insert into**, **Wrap in** and **Unwrap**, **Duplicate**, **Delete**, **Move up** and **Move down**, **Choose what holds it**, and, for a table's row, **Add a row above** or **below** and its columns.

On the pages:

- **Drag** placed items, the edges of a size element and the edges of a table's columns. They snap to a millimetre grid and to other items; hold Alt to place freely.
- **Drag any other element** to another place in a column or a row. A line shows where it will go, with a mark across each end, and the column or row it goes into is outlined. In the middle of a row it goes between the row's items; near the row's top or bottom edge, it goes above or below the row instead. Where it can't go, the pointer says so. Hold Ctrl (Cmd on macOS) to put a copy there, and press Esc to leave it where it was. The pages scroll when you drag near their edge. A click on the chosen element, with no drag, still chooses what's innermost under the pointer.
- **Nudge** a placed item with the arrow keys, half a millimetre at a time, or a tenth with Shift.
- **Zoom** from 25% to 800% with Ctrl and the mouse wheel, or fit the pages to the width or the page.

## Placing the model's properties

The model panel shows what the template is for. A value shows its sort (text, number, date, time or yes or no), and a property's documentation, where your project has it, shows as you point at it. Put a property into the template in one of two ways:

- **Drag it** onto the outline or the pages.
- **Choose it,** choose an element, and press **Use**.

Where it goes depends on what it is:

| Property | Goes |
| -------- | ---- |
| A value | Into text, as a placeholder at the end, such as `{{ShipTo.Name}}`, in the last run's style; or into a barcode's data. The format box writes it with a .NET format, such as `d` for a short date or `C` for money. |
| An image | Into an image, which then shows the model's picture. |
| A collection | Onto a column or a table's row, which then repeats for each item. Dropped on a cell, the cell's row repeats. |

Inside a repeat, paths are relative to the item: a line's `{{Quantity}}` rather than `{{Lines.Quantity}}`. The designer writes `$root.` before a root property used there. Using an item's property outside its repeat is refused, and the designer says where it can go. [The template file format](/docs/guides/template-file-format/#placeholders) has the whole syntax.

**Design** shows each placeholder as its path, in blue, and marks repeated elements with ↻ and conditional ones with ?. A path the model hasn't is in red and underlined, and listed under **Paths not in the model**; click one to choose where it's used.

**Filled** shows the pages as they'll print: filled with the sample data, or with values made up from the model when there's none. Made-up values are names, numbers, dates and times, a stand-in picture, and three items for each collection. Elements can still be chosen while the pages are filled, but nothing is dragged.

### Where the model comes from

The designer takes the model from the first of these it has:

1. **A model description** (`.lpdm`), written by the build from your `DocumentModelContext`. It has the whole model, with each property's kind, sort and documentation. Where a context describes several models, choose one. The template then names it, so loading it for another model fails.
2. **Your application's own model,** given to the control with `UseModel`.
3. **Sample data:** the model is guessed from the JSON's properties.
4. **The template's own placeholders,** when there's nothing else. Only the paths the template already uses are offered.

## Describe your model for the designer

The designer runs without your code, so it reads your model from a description the build writes. Set one property in the project that has your `DocumentModelContext`:

```xml
<PropertyGroup>
	<LatiprimereWriteDocumentModels>true</LatiprimereWriteDocumentModels>
</PropertyGroup>
```

Each build then writes `<context>.lpdm`, such as `OrderModels.lpdm`, to the output folder. Set `LatiprimereDocumentModelsPath` to write it somewhere else, such as a folder the designers share. The description holds the models' names and their properties' names, kinds, sorts and documentation summaries, with no values and no code. [The template file format](/docs/guides/template-file-format/#model-descriptions) describes it.

The source generator writes the file through the compiler's generated files, so the property turns on `EmitCompilerGeneratedFiles`. A property's documentation goes in only when the project generates documentation (`GenerateDocumentationFile`).

Give designers sample data too: a JSON object shaped like your model, such as one of your orders as your API returns it. The pages filled with it show long names, empty notes and long lists as they'll really print.

## The control in your own app

Add the package to an Avalonia app:

```sh
dotnet add package Latiprimere.Documents.Designer --prerelease
```

It needs Avalonia 12. Put the control where the designer goes:

```xml
<Window xmlns:designer="using:Latiprimere.Documents.Designer" ...>
	<designer:DocumentDesigner x:Name="Designer" />
</Window>
```

Open a template, let the user change it, and save it when they're done:

```csharp
// Open a template from your store, and offer your model's properties
this.Designer.Open(DocumentTemplate.Load(stream));
this.Designer.UseModel(OrderModels.Default.Order);

// Show it filled with an order of your own, as JSON
using Stream sample = File.OpenRead("order.json");
this.Designer.OpenSampleData(sample, "order.json");

// Save it once the user has changed it
if (this.Designer.IsModified)
{
	using FileStream file = File.Create(path);
	this.Designer.ToTemplate().Save(file);
	this.Designer.MarkSaved();
}
```

| Member | Does |
| ------ | ---- |
| `Open(template)` | Shows a template, with an empty history. |
| `ToTemplate()` | Gives the template as it now is, with its model name and culture. |
| `IsModified`, `MarkSaved()`, `DocumentChanged` | Follow the user's changes, to ask before they're lost. |
| `UseModel(model)` | Offers your model's properties, from its generated `DocumentModelType`. |
| `OpenModelDescription(stream)` | Offers the properties of a model in a `.lpdm` description. |
| `OpenSampleData(stream)` | Fills the pages with a JSON object, and shows them filled. |
| `IsFilled` | Whether the pages show the sample data, or the placeholders. |
| `ToDocument(filled)` | The document as it would print, filled or with its placeholders, to save as PDF, preview or print. |

To print what the user designed, pass `ToDocument(true)` to [`Document.WritePdf`](/docs/guides/making-documents/), then print the PDF as in [your first print job](/docs/getting-started/first-print-job/). Or fill `ToTemplate()` with real data, as in [Document templates](/docs/guides/document-templates/#fill-it-from-your-model). `ToDocument` throws `DocumentTemplateException` when the sample data doesn't fit the template.

The designer draws the pages with PDFium, from `Latiprimere.Rendering.Pdfium`, which the package brings with it. The [demo's Designer page](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Demo/Views/DesignerPageView.axaml) is a complete example.

Avalonia's packages include a build task, Avalonia.BuildServices, that sends Avalonia telemetry about each build. Latiprimere's own projects leave it out; to leave it out of yours, set the environment variable `AVALONIA_TELEMETRY_OPTOUT` to `1`, or see [Avalonia's documentation](https://docs.avaloniaui.net/).

## Not in the designer yet

- **Text is typed in the properties panel,** not on the pages.
- **One element is chosen at a time,** by clicking it: there's no choosing several, or by dragging a rectangle, and no tools to align elements to each other.
- **Conditions,** `when` and `unless`, are kept and shown with a ?, but are set in the template's JSON or in code.
- **A placeholder is shown in colour,** not as a chip, as text has no background.
