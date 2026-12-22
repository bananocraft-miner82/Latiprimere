using System;
using System.IO;
using System.Linq;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;
using Xunit;

namespace LatiprimereExamples.Tests;

/// <summary>
/// The templates Latiprimere Designer starts from: the files kept are what the code makes, and each fills on one page.
/// After a change to <see cref="StarterTemplates"/>, write the files again with
/// <c>dotnet run --project samples/Latiprimere.Examples -- save-starters samples/Latiprimere.Examples/Templates</c>.
/// </summary>
public sealed class StarterTemplatesTests
{
	[Fact]
	public void GivenTheInvoiceWhenBuiltThenTheFilesKeptAreItsOwn()
	{
		// Act
		DocumentTemplate template = StarterTemplates.Invoice(DocumentImage.FromFile(StarterTemplatesTests.Kept("logo.png")));

		// Assert
		StarterTemplatesTests.AssertKept("invoice", template, nameof(InvoiceModels), InvoiceModels.Default.Invoice, StarterTemplates.SampleInvoice);
	}

	[Fact]
	public void GivenThePackingSlipWhenBuiltThenTheFilesKeptAreItsOwn()
	{
		// Act and assert
		StarterTemplatesTests.AssertKept("packing-slip", StarterTemplates.PackingSlip(), nameof(OrderModels), OrderModels.Default.Order, MakingDocuments.SampleOrder);
	}

	[Fact]
	public void GivenTheLabelWhenBuiltThenTheFilesKeptAreItsOwn()
	{
		// Act and assert
		StarterTemplatesTests.AssertKept("shipping-label", StarterTemplates.ShippingLabel(), nameof(ShipmentModels), ShipmentModels.Default.Shipment, StarterTemplates.SampleShipment);
	}

	[Fact]
	public void GivenAnInvoicesLinesWhenAddedUpThenItsTotalsAreToThePenny()
	{
		// Arrange
		Invoice invoice = StarterTemplates.SampleInvoice with { Lines = [new InvoiceLine("Pencil", 3, 0.35m), new InvoiceLine("Rubber", 1, 0.22m)], VatRate = 0.175m };

		// Assert: 17.5% of 1.27 is 0.22225
		Assert.Equal(1.05m, invoice.Lines[0].Amount);
		Assert.Equal(1.27m, invoice.Subtotal);
		Assert.Equal(0.22m, invoice.Vat);
		Assert.Equal(1.49m, invoice.Total);
	}

	/// <summary>
	/// Checks a template's kept files against what the code makes, and that it loads for its model and fills on a page.
	/// </summary>
	/// <typeparam name="TModel">The model.</typeparam>
	/// <param name="name">The files' name.</param>
	/// <param name="template">The template the code makes.</param>
	/// <param name="context">The model's context.</param>
	/// <param name="model">The model's type.</param>
	/// <param name="sample">The sample data.</param>
	private static void AssertKept<TModel>(string name, DocumentTemplate template, string context, DocumentModelType<TModel> model, TModel sample)
	{
		string path = StarterTemplatesTests.Kept(name);

		// By what's in them, as compression may differ from one version of .NET to another
		using FileStream kept = File.OpenRead(path + DocumentTemplate.FileExtension);
		DocumentTemplate<TModel> loaded = DocumentTemplate.Load(kept, model);
		Assert.Equal(StarterTemplatesTests.Parts(template), StarterTemplatesTests.Parts(loaded));
		Assert.Equal(1, loaded.Build(sample).CountPages());

		Assert.Equal(StarterTemplatesTests.Lines(StarterTemplates.ToJson(sample)), StarterTemplatesTests.Lines(File.ReadAllText(path + ".json")));
		Assert.Equal(
			StarterTemplatesTests.Lines(File.ReadAllText(StarterTemplates.DescriptionPath(context))),
			StarterTemplatesTests.Lines(File.ReadAllText(path + DocumentModelDescription.FileExtension)));
		Assert.True(File.Exists(path + ".png"));
	}

	/// <summary>
	/// Gets what a template's file holds.
	/// </summary>
	/// <param name="template">The template.</param>
	/// <returns>Each file in it, with its content.</returns>
	private static string[] Parts(DocumentTemplate template)
	{
		using MemoryStream saved = new MemoryStream();
		template.Save(saved);
		using System.IO.Compression.ZipArchive zip = new System.IO.Compression.ZipArchive(new MemoryStream(saved.ToArray()));

		return zip.Entries.Select(entry =>
		{
			using Stream stream = entry.Open();
			using MemoryStream content = new MemoryStream();
			stream.CopyTo(content);

			return entry.FullName + " " + Convert.ToBase64String(content.ToArray());
		}).ToArray();
	}

	/// <summary>
	/// Gets a text's lines, however they end.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The lines.</returns>
	private static string[] Lines(string text)
	{
		return text.TrimEnd().Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
	}

	/// <summary>
	/// Gets the path of a file kept with the examples, which the build copies.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>The path.</returns>
	private static string Kept(string name)
	{
		return Path.Combine(AppContext.BaseDirectory, "Templates", name);
	}
}
