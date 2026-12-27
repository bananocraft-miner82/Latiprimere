---
title: Document templates
description: Save a document's layout as an .lpdt template with placeholders, fill it from your own types or from JSON, check it when you build, and load templates from others safely.
sidebar:
  order: 7
---

A template is a [document](/docs/guides/making-documents/) with placeholders where its data goes, saved as an `.lpdt` file. Fill it from an object of your own type, or from JSON, and you have a document that prints, previews and saves as PDF as any other. The layout can then live outside your code: in a database, a folder of templates per customer, or a file someone else changes.

Templates are part of `Latiprimere.Documents`:

```sh
dotnet add package Latiprimere.Documents --prerelease
```

The code on this page is in the [Examples sample](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Examples), in `DocumentTemplates.cs`, and is built with every change. It saves the packing slip from [Making documents](/docs/guides/making-documents/) as a template for an `Order`. To design the layout by eye instead, start with [Print an invoice from your own class](/docs/guides/print-an-invoice-from-your-own-class/).

## Describe your model

A template reads your data without reflection, so it works with trimming and Native AOT. A source generator in the package writes the code that reads it: mark a partial class with the types your templates are for.

```csharp
[DocumentModel(typeof(Order))]
internal sealed partial class OrderModels : DocumentModelContext;
```

The generator describes `Order` and every type reachable from its public properties: `Address`, and `OrderLine` through the list of lines. Your types needn't be partial, or in the same project. `OrderModels.Default.Order` is the description you pass to a template.

A property is a value when it's a string, a number, a date or time, a `bool`, an enum or anything else formattable; a collection when it's an array or `IEnumerable<T>` of objects; an image when it's `byte[]`, `ReadOnlyMemory<byte>`, `Memory<byte>` or a `Stream`; and otherwise an object with properties of its own. One the generator can't describe, such as a list of strings, is left out, with a message saying why, and a template that uses it fails to load.

## Make a template and save it

Describe the document as you would in code, with `Placeholder.For(path)` where a value goes, and save it:

```csharp
public static void SavePackingSlipTemplate(string path)
{
	DocumentTemplate<Order> template = DocumentTemplate.Create(OrderModels.Default.Order, PageSettings.For(MediaSize.A4), DocumentTemplates.DescribePackingSlip);

	using FileStream file = File.Create(path);
	template.Save(file);

	Console.WriteLine($"Saved the template with the placeholders {string.Join(", ", template.Paths)}");
}
```

```csharp
public static void DescribePackingSlip(DocumentBuilder document)
{
	document.Information(title: "Packing slip", author: "Corner Shop");
	document.DefaultTextStyle(TextStyle.Default.WithSize(10));

	document.Header(header =>
	{
		header.StackHorizontally(row =>
		{
			row.RelativeItem(1).AlignMiddle().Text("Corner Shop", TextStyle.Default.WithSize(18).Bold());
			row.Item(Length.FromMillimeters(60)).Barcode(BarcodeKind.Code128, Placeholder.For("Number"), Length.FromMillimeters(12));
		});
		header.Spacing(Length.FromMillimeters(2));
		header.HorizontalLine();
	});

	document.Content(content =>
	{
		content.Spacing(Length.FromMillimeters(6));
		content.Text(text => text.Span("Packing slip ", TextStyle.Default.WithSize(14).Bold()).Value(Placeholder.For("Number"), TextStyle.Default.WithSize(14)));
		content.Text(text => text.Span("Ordered ").Value(Placeholder.For("Date", "d MMMM yyyy")));
		content.Spacing(Length.FromMillimeters(6));

		content.Text("Ship to", TextStyle.Default.Bold());
		content.Text(Placeholder.For("ShipTo.Name"));
		content.Text(Placeholder.For("ShipTo.Street"));
		content.Text(text => text.Value(Placeholder.For("ShipTo.City")).Span(" ").Value(Placeholder.For("ShipTo.Postcode")));
		content.Text(Placeholder.For("ShipTo.Country"));
		content.Spacing(Length.FromMillimeters(6));

		content.Table(table =>
		{
			table.Columns(columns => columns.Fixed(Length.FromMillimeters(30)).Relative().Auto());
			table.HeaderStyle(TextStyle.Default.Bold());
			table.AlternateRowBackground(Color.FromGray(240));
			table.Header("Item", "Description", "Quantity");
			table.RowsFor("Lines", row => row.Cells(Placeholder.For("Sku"), Placeholder.For("Product"), Placeholder.For("Quantity")));
		});

		content.When("Note").StackVertically(note =>
		{
			note.Spacing(Length.FromMillimeters(6));
			note.Border(Length.FromPoints(0.5)).Padding(Length.FromMillimeters(3)).Text(Placeholder.For("Note"), TextStyle.Default.Italic());
		});
	});

	document.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
}
```

Against the packing slip in code, three things change:

- **Values become placeholders.** `Placeholder.For("ShipTo.Name")` is a whole text; `text.Value(...)` puts one inside text with other spans. Placeholders go in text, barcode data and images: an image placeholder names a `byte[]` or `Stream` property. Sizes, colours and styles stay the template's.
- **A loop becomes a repetition.** `table.RowsFor("Lines", ...)` makes a row for each line, with paths inside relative to the line. `content.Repeat("Lines")` does the same for any element. Inside a repetition, `$root.Number` reaches back to the model, and `$index` is the item's number, from 1.
- **An `if` becomes a condition.** `content.When("Note")` shows what follows only when the value is `true`, isn't null, and isn't an empty string or collection; `Unless` is the reverse. There are no comparisons or arithmetic: work them out in your model, as a `bool` or a value, so a template stays a layout rather than a program.

A placeholder takes a .NET format after its path: `Placeholder.For("Date", "d MMMM yyyy")`, or `Placeholder.For("Total", "C")` for money. Values are formatted in the template's culture, the invariant culture unless you give one with `WithCulture`. A value that's missing, because something along its path is null, prints nothing, or the placeholder's `defaultValue` if it has one.

Placeholders are only ever made with `Placeholder.For`. Text from your data that happens to contain `{{` is printed as it is, never read as a placeholder.

## Fill it from your model

Load the template with the model's description, and build a document from each order:

```csharp
public static async Task PrintFromTemplateAsync(IPrinter printer, string path, Order order)
{
	using FileStream file = File.OpenRead(path);
	DocumentTemplate<Order> template = DocumentTemplate.Load(file, OrderModels.Default.Order);

	IPrintJob job = await printer.PrintAsync(template, order);

	Console.WriteLine($"Sent the packing slip for {order.Number} as job {job.Id}");
}
```

`PrintAsync` fills the template from the order and prints it on the template's paper; give it `PrintOptions` for anything else, such as copies. `Load` checks the file against the model before it gives you the template: that each path exists, that a repetition names a collection and an image names bytes or a stream. Every problem is listed together, in a `DocumentTemplateException`, each with where it is in the file. A template that loads never fails to fill for a reason it could have found. A template is immutable, so load it once and build documents from it on as many threads as you like.

The same template saves a PDF as easily as it prints:

```csharp
public static void SaveFromTemplate(string path, Order order, string pdfPath)
{
	using FileStream file = File.OpenRead(path);
	DocumentTemplate<Order> template = DocumentTemplate.Load(file, OrderModels.Default.Order);

	using FileStream pdf = File.Create(pdfPath);
	template.Build(order).WritePdf(pdf);
}
```

The slip filled from the template is the same, byte for byte, as the one built in code.

## Fill it from JSON

A template can be filled with no type of yours at all, from an API's JSON or a file:

```csharp
public static void SaveFromJson(string path, string jsonPath, string pdfPath)
{
	using FileStream file = File.OpenRead(path);
	DocumentTemplate template = DocumentTemplate.Load(file);

	using JsonDocument data = JsonDocument.Parse(File.ReadAllText(jsonPath));
	Document slip = template.Build(DocumentModel.FromJson(data.RootElement));

	using FileStream pdf = File.Create(pdfPath);
	slip.WritePdf(pdf);

	Console.WriteLine($"Filled {path} from {jsonPath}: {slip.CountPages()} page(s) in {pdfPath}");
}
```

With this `order.json`:

```json
{
  "Number": "SO-4711",
  "Date": "10 December 2026",
  "ShipTo": {
    "Name": "Ann Example",
    "Street": "1 High Street",
    "City": "Leeds",
    "Postcode": "LS1 4AP",
    "Country": "United Kingdom"
  },
  "Lines": [
    { "Sku": "WID-001", "Product": "Widget", "Quantity": 2 },
    { "Sku": "GAD-007", "Product": "Gadget, boxed", "Quantity": 1 },
    { "Sku": "SPR-030", "Product": "Sprocket, large", "Quantity": 10 }
  ],
  "Note": "Leave with a neighbour if no one is in"
}
```

JSON has no dates, so a date is a string, printed as it's written: formats apply to numbers, and to the dates and other values of a typed model, not to strings. `DocumentModel.FromDictionary` takes values from a dictionary in the same way.

Without a type, nothing can be checked when the template is loaded, so a path the data doesn't have throws a `DocumentTemplateException` when the document is built, naming the path. A null value is missing, as with a model, and prints nothing.

### From the command line

The [CLI sample](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Cli) fills a template from a JSON file and prints it, with `print`'s options, on the template's paper unless `--paper` says otherwise:

```sh
Latiprimere.Cli print-template <printer-id> packing-slip.lpdt order.json --copies 2
```

## Check templates when you build

Add your templates to the project as `AdditionalFiles`, and the build checks each against the model it names:

```xml
<ItemGroup>
	<AdditionalFiles Include="Templates\*.lpdt" />
</ItemGroup>
```

A placeholder misspelt in a template is then a build warning, on the template's file:

| Code     | Severity | Means |
| -------- | -------- | ----- |
| `LPDT010` | Warning  | A path in the template doesn't fit its model: it doesn't exist, or a repetition names something that isn't a collection. |
| `LPDT011` | Warning  | The template can't be checked: it isn't a template file, its JSON can't be read, or it's in a format version the build doesn't know. |
| `LPDT012` | Warning  | The template is for a model no `DocumentModelContext` in the project describes. |
| `LPDT001` | Error    | A class marked `[DocumentModel]` can't be completed: it must derive from `DocumentModelContext` and be `partial`, and can't be generic, abstract or static. |
| `LPDT002` | Error    | A type given to `[DocumentModel]` can't be a model, such as a value or a collection, or one the context can't reach. |
| `LPDT003` | Info     | A property isn't described for templates, and why. |
| `LPDT004` | Error    | Two model types would have the same name in one context; describe them in different contexts. |

Set `TreatWarningsAsErrors`, or raise `LPDT010` to an error in `.editorconfig`, to stop a build with a template that doesn't fit.

## Templates from others

A template may come from a customer or a database, so loading one is safe by design: no code in it runs, no type is found by a name in the file, and nothing outside the file is read; images come only from inside it. Loading is limited, so a file can't fill memory. The defaults suit templates with a few images or fonts; a template carrying a large CJK font may need a larger `MaxSize`:

| Limit                 | Default    | |
| --------------------- | ---------- | --- |
| `MaxEntries`          | 1,000      | Files in the ZIP. |
| `MaxSize`             | 64 MiB     | The files' size together, unpacked. |
| `MaxCompressionRatio` | 1,000      | How much a file over 1 MiB may expand when unpacked; beyond it, it's taken for a ZIP bomb. |
| `MaxJsonDepth`        | 64         | How deeply the JSON nests. |
| `MaxElements`         | 100,000    | Elements, runs, rows, cells and font families together. |
| `MaxFontFaces`        | 256        | Font faces the template's families use; each is read and checked on its own. |
| `MaxBuildElements`    | 1,000,000  | Elements, runs, rows and cells a built document may have, after every repeated part is filled. |

Names that would leave the archive are refused, and a document built from a template can't run past 10,000 pages. `MaxElements` counts what the file holds, and `MaxBuildElements` what it makes: a template's repeats nested in each other multiply, so a small file and a large model could otherwise make millions of elements. An image from the model that is repeated, such as a logo on every line, is read once.

Some things are refused whatever the limits, as no real template needs them: a format asking for more than two digits of precision, such as `F100`; a page-number format over 64 characters, or with a width or precision over two digits; and a document that would take more than 25 million elements to lay out, counting its headers and footers on every page. In images, a PNG declaring a size past the limits is refused from its header, before it is read, and an interlaced PNG is refused if it would need more than 256 MiB to unpack. A template's fonts are read by the same checks as fonts loaded in code: each face is at most 64 MB, its tables are checked before they're used, its glyphs' outlines are bounded in their depth and steps, a font with more kerning than a real font has is read without kerning, and a font whose licence doesn't allow embedding is refused. A family has at most 32 fallbacks, going at most 8 families deep. A Code 128 or Code 39 barcode holds up to 256 characters.

Lower the limits for files people upload, and show them what's wrong with a file rather than throwing. `Load` reads the stream synchronously, as from a file or an uploaded file's `IFormFile.OpenReadStream()`, which is buffered. ASP.NET Core's request body refuses synchronous reads: use `await DocumentTemplate.LoadAsync(request.Body, model, limits, cancellationToken)`, which takes the same arguments and throws the same exceptions:

```csharp
public static DocumentTemplate<Order>? LoadUpload(Stream upload)
{
	DocumentTemplateLimits limits = DocumentTemplateLimits.Default with { MaxSize = 4 * 1024 * 1024, MaxEntries = 50 };

	try
	{
		return DocumentTemplate.Load(upload, OrderModels.Default.Order, limits);
	}
	catch (DocumentTemplateException exception)
	{
		foreach (DocumentTemplateProblem problem in exception.Problems)
		{
			Console.WriteLine($"{problem.Location}: {problem.Message}");
		}

		return null;
	}
}
```

Each problem's `Location` says where it is, the file in the template and the place in it, such as `document.json: content.children[2].runs[0]`; its `Path` is the placeholder's path, where there is one, and its `Message` says what's wrong. Serve or accept templates as `application/vnd.latiprimere.document-template+zip`, which is `DocumentTemplate.MediaType`.

## Versions

Every template records its format version, 1 for now. Each release of Latiprimere reads every earlier version, and a file of a later version throws, saying a later release is needed. Nothing in a file is ignored: an element, a property or a value the release doesn't know throws, rather than printing without it. [The template file format](/docs/guides/template-file-format/) describes the file, for tools that write templates.

## Design templates by eye

[Latiprimere Designer](/docs/guides/designing-documents/), or its control in your own Avalonia app, designs templates on the pages as they print, offering your model's properties to place as placeholders. It saves the same `.lpdt` files, so everything on this page applies to them. Set `LatiprimereWriteDocumentModels` in your project to give it your model, as [Designing documents](/docs/guides/designing-documents/#describe-your-model-for-the-designer) says.

## Any document is a template

`DocumentTemplate.FromDocument(document)` saves a document with no placeholders, such as one built in code: a template of a fixed document, to print again later. `DocumentTemplate.Create(page, build)` makes a template with placeholders but no model type, to fill only from JSON or a dictionary.
