---
title: Print an invoice from your own class
description: From a C# class to a printed page, step by step - describe the class, design its invoice by eye in Latiprimere Designer, and print any instance of it with one call.
sidebar:
  order: 8
---

This guide goes from a class of yours to a printed page. You describe the class to templates, design the page by eye, and print an object with one call:

```csharp
await printer.PrintAsync(template, invoice);
```

The code on this page is in the [Examples sample](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Examples), in `Invoice.cs`, `InvoiceModels.cs`, `SampleDataJson.cs` and `PrintingInvoices.cs`, and is built with every change. It needs `Latiprimere.Documents`, with the packages from [Your first print job](/docs/getting-started/first-print-job/):

```sh
dotnet add package Latiprimere.Documents --prerelease
```

## 1. Write the class

```csharp
internal sealed record Invoice(string Number, DateTime Date, DateTime DueDate, Company Seller, Address Customer, IReadOnlyList<InvoiceLine> Lines, decimal VatRate, string PaymentTerms)
{
	public decimal Subtotal
	{
		get
		{
			return this.Lines.Sum(line => line.Amount);
		}
	}

	public decimal Vat
	{
		get
		{
			return Math.Round(this.Subtotal * this.VatRate, 2, MidpointRounding.AwayFromZero);
		}
	}

	public decimal Total
	{
		get
		{
			return this.Subtotal + this.Vat;
		}
	}
}

internal sealed record InvoiceLine(string Description, int Quantity, decimal UnitPrice)
{
	public decimal Amount
	{
		get
		{
			return this.Quantity * this.UnitPrice;
		}
	}
}
```

`Company` and `Address` are plain records of strings. The class works out its own totals: **a template has no arithmetic,** so a total is a property like any other, in code you can test, and rounded the way your accounts need it.

## 2. Describe it to templates

Mark a partial class with it. A source generator writes the code that reads your class, without reflection, so it works with trimming and Native AOT:

```csharp
[DocumentModel(typeof(Invoice))]
internal sealed partial class InvoiceModels : DocumentModelContext;
```

Then have the build write the description the designer reads, with one property in the project file:

```xml
<PropertyGroup>
	<LatiprimereWriteDocumentModels>true</LatiprimereWriteDocumentModels>
</PropertyGroup>
```

Build, and there's a `.lpdm` file in the output folder, named after the context, such as `MyShop.InvoiceModels.lpdm`.

## 3. Save an invoice as sample data

The designer fills the pages with real data as you work, from a JSON file. Write one from an invoice of yours, through a `System.Text.Json` context, so it needs no reflection and works trimmed or with Native AOT too:

```csharp
[JsonSerializable(typeof(Invoice))]
internal sealed partial class SampleDataJson : JsonSerializerContext;
```

```csharp
public static void SaveSampleData(Invoice invoice, string path)
{
	File.WriteAllText(path, JsonSerializer.Serialize(invoice, SampleDataJson.Default.Invoice));
}
```

Choose one with a long name and plenty of lines, to see how they fit.

## 4. Design the page

Start [Latiprimere Designer](/docs/guides/designing-documents/#latiprimere-designer). It opens with a blank A4 page.

:::tip
To start from a finished invoice instead, choose **New…**, then **Invoice**, and change what you like. It's designed for the class on this page.
:::

1. **Open the model.** In the model panel, press **Open model…** and choose the `.lpdm` file, then **Open sample data…** and choose the JSON file. The panel lists the invoice's properties, and the page switches to **Filled**. Choose **Design** to go on.
2. **Set the culture.** In the document's properties, on the right, set **Culture** to the one your amounts and dates are for, such as `en-GB`. Choose **Content** in the outline and set its **Spacing** to 5 mm, to keep the parts of the page apart.
3. **The top.** Drag a **Panel** from the toolbox onto the page, and set its **Mode**, in the properties, to **Stack horizontally**. It has one text in it. Drag an **Image** onto the text's left, press **Choose image…**, and drag its corner to the size you want. Drag a **Text** onto the panel's right, for the number and dates. Then type the seller's address in the text beside the image, a placeholder to a line:

   ```text
   {{Seller.Name}}
   {{Seller.Street}}
   {{Seller.City}} {{Seller.Postcode}}
   ```

4. **The customer.** Open **Customer** in the model panel, and drag **Name** onto the blank page below the panel. It's put there as a text of its own. Type the rest of the address under it.
5. **The number and dates.** In the panel's last text, type `Invoice {{Number}}`, and on the lines below, `Date: {{Date:d}}` and `Pay by: {{DueDate:d}}`. Set its **Alignment** to **Right**.
6. **The lines.** Drag **Lines** onto the page, under the customer. Tick the values to have as columns, and press **Make the table**. The headings, the alignment and the row that repeats are made for you.
7. **The totals.** Drag **Subtotal** onto the page, under the table, and make its text a line for each amount, with the format `C` for money. Set its **Alignment** to **Right**. Then drag **PaymentTerms** below it.

   ```text
   Subtotal: {{Subtotal:C}}
   VAT: {{Vat:C}}
   Total: {{Total:C}}
   ```

8. **The page number.** From **Header and footer** on the toolbar, add a **Footer**. It comes with the page's number, as `Page {{$page}} of {{$pages}}`.
9. **Check it.** Choose **Filled** to see it as it'll print, then **Save** it, as `invoice.lpdt`.

## 5. Print it

Load the template for your class, and print any invoice through it:

```csharp
public static async Task PrintAsync(IPrinter printer, string templatePath, Invoice invoice)
{
	using FileStream file = File.OpenRead(templatePath);
	DocumentTemplate<Invoice> template = DocumentTemplate.Load(file, InvoiceModels.Default.Invoice);

	IPrintJob job = await printer.PrintAsync(template, invoice);

	Console.WriteLine($"Sent invoice {invoice.Number} as job {job.Id}");
}
```

[Your first print job](/docs/getting-started/first-print-job/) shows how to get the printer. The invoice prints on the template's paper; pass `PrintOptions` for copies, two-sided printing and the rest. `Load` checks the template against the class, and says what's wrong, all at once, if a placeholder names a property it doesn't have.

A template never changes once loaded, so load it once and print every invoice through it, on as many threads as you like.

To send the invoice by email, save it as PDF from the same template:

```csharp
public static void SavePdf(string templatePath, Invoice invoice, string pdfPath)
{
	using FileStream file = File.OpenRead(templatePath);
	DocumentTemplate<Invoice> template = DocumentTemplate.Load(file, InvoiceModels.Default.Invoice);

	using FileStream pdf = File.Create(pdfPath);
	template.Build(invoice).WritePdf(pdf);
}
```

## Keep the two in step

Add the template to your project, and every build checks it against the class, so renaming a property the invoice prints is a warning in the build rather than an exception at the printer:

```xml
<ItemGroup>
	<AdditionalFiles Include="Templates\*.lpdt" />
	<None Include="Templates\*.lpdt" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

[Document templates](/docs/guides/document-templates/#check-templates-when-you-build) lists what it checks. [Designing documents](/docs/guides/designing-documents/) has everything else the designer does.
