using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Testing.Raster;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests.Raster;

/// <summary>
/// Booklets over IPP and CUPS: asked of a printer that makes them, laid out here as raster for one that doesn't, and
/// refused where neither can be done (ADR 0084).
/// </summary>
public sealed class IppBookletTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://192.168.1.20:631/ipp/print"); // Printer under test

	[Theory]
	[InlineData(new[] { "none", "booklet", "signature" }, "booklet")]
	[InlineData(new[] { "none", "signature" }, "signature")]
	public async Task GivenAPrinterThatMakesBookletsWhenAPdfIsSubmittedThenItIsAskedToTwoSidedOnTheShortEdge(string[] listed, string sent)
	{
		// Arrange
		FakeIppClient client = IppBookletTests.CreateClient(IppBookletTests.Listing(listed), []);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer: null, ["application/pdf"]);

		// Act
		await printer.SubmitAsync(IppBookletTests.Pdf(), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert — copies are whole booklets
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal("application/pdf", request.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Equal(sent, request.JobTemplateAttributes?.ImpositionTemplate?.Value.Value);
		Assert.Equal(Sides.TwoSidedShortEdge, request.JobTemplateAttributes?.Sides?.Value);
		Assert.Equal(MultipleDocumentHandling.SeparateDocumentsCollatedCopies, request.JobTemplateAttributes?.MultipleDocumentHandling?.Value);
	}

	[Fact]
	public async Task GivenAPrinterThatDoesntMakeBookletsWhenAPdfIsSubmittedThenItIsLaidOutHereAsRasterTwoSidedOnTheShortEdge()
	{
		// Arrange: five pages, padded to eight, so two sheets and four sides
		FakeIppClient client = IppBookletTests.CreateClient(IppBookletTests.TwoSided(new PrinterDescriptionAttributes()), RasterJobPlannerTests.PwgAttributes("sgray_8"));
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(pageCount: 5);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer, ["application/pdf", "image/pwg-raster"]);

		// Act
		await printer.SubmitAsync(IppBookletTests.Pdf(), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert — nothing for the printer to lay out again
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal("image/pwg-raster", request.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Null(request.JobTemplateAttributes?.ImpositionTemplate);
		Assert.Equal(Sides.TwoSidedShortEdge, request.JobTemplateAttributes?.Sides?.Value);
		RasterDocument raster = RasterDocumentReader.Read(Assert.Single(client.ReceivedDocuments));
		Assert.Equal(4, raster.Pages.Count);
	}

	[Fact]
	public async Task GivenAOneSidedPrinterThatDoesntMakeBookletsWhenAPdfIsSubmittedThenNotSupportedBeforeAnythingIsRendered()
	{
		// Arrange: Latiprimere could lay the booklet out, but the printer can't print its sides back to back
		FakeIppClient client = IppBookletTests.CreateClient(new PrinterDescriptionAttributes { SidesSupported = new IppValue<Sides[]>([Sides.OneSided]) }, RasterJobPlannerTests.PwgAttributes("sgray_8"));
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(pageCount: 5);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer, ["application/pdf", "image/pwg-raster"]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppBookletTests.Pdf(), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("two-sided", exception.Message, StringComparison.Ordinal);
		Assert.Contains("ipp://192.168.1.20:631/ipp/print", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
		Assert.Empty(client.ReceivedDocuments);
	}

	[Fact]
	public async Task GivenACupsQueueThatDoesntMakeBookletsWhenAPdfIsSubmittedThenNotSupportedBeforeSending()
	{
		// Arrange: a queue whose formats aren't known, so Latiprimere can't render for it
		FakeIppClient client = IppBookletTests.CreateClient(new PrinterDescriptionAttributes(), []);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer: null, formats: null);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppBookletTests.Pdf(), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("booklets", exception.Message, StringComparison.Ordinal);
		Assert.Contains("ipp://192.168.1.20:631/ipp/print", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData("PagesPerSheet")]
	[InlineData("LongEdge")]
	[InlineData("OneSided")]
	[InlineData("Uncollated")]
	public async Task GivenABookletWithASettingThatWouldUndoItWhenSubmittedThenArgumentExceptionBeforeAsking(string setting)
	{
		// Arrange
		FakeIppClient client = IppBookletTests.CreateClient(IppBookletTests.Listing("booklet"), []);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer: null, ["application/pdf"]);
		PrintOptions options = setting switch
		{
			"PagesPerSheet" => new PrintOptions { Booklet = true, PagesPerSheet = 2 },
			"LongEdge"      => new PrintOptions { Booklet = true, Duplex = DuplexMode.LongEdge },
			"OneSided"      => new PrintOptions { Booklet = true, Duplex = DuplexMode.OneSided },
			_               => new PrintOptions { Booklet = true, Collate = false },
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppBookletTests.Pdf(), options, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Empty(client.GetPrinterAttributesRequests);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenRawDataWhenSubmittedAsABookletThenNotSupportedBeforeAsking()
	{
		// Arrange
		FakeIppClient client = IppBookletTests.CreateClient(IppBookletTests.Listing("booklet"), []);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer: null, formats: null);
		using MemoryStream data = new MemoryStream([0x1B, 0x40]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromRaw(data), new PrintOptions { Booklet = true }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Empty(client.GetPrinterAttributesRequests);
	}

	[Fact]
	public async Task GivenABookletAndTheVendorOptionWhenSubmittedThenRefusedAsSetTwice()
	{
		// Arrange
		FakeIppClient client = IppBookletTests.CreateClient(IppBookletTests.Listing("booklet"), []);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, rasterizer: null, ["application/pdf"]);
		PrintOptions options = new PrintOptions
		{
			Booklet       = true,
			VendorOptions = new Dictionary<string, string> { ["ipp:imposition-template"] = "signature" }
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppBookletTests.Pdf(), options, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Contains("ipp:imposition-template", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData(new[] { "booklet" }, false, false, true)] // It makes them, its own sides its own business
	[InlineData(new string[0], true, true, true)]         // Latiprimere lays them out for it to print two-sided
	[InlineData(new string[0], true, false, false)]       // Latiprimere could, but it prints one side only
	[InlineData(new string[0], false, true, false)]       // Neither
	public async Task GivenAPrinterWhenItsCapabilitiesAreReadThenItSupportsBookletsWhereEitherCanMakeThem(string[] listed, bool hasRasterizer, bool twoSided, bool expected)
	{
		// Arrange
		PrinterDescriptionAttributes attributes = IppBookletTests.Listing(listed);
		FakeIppClient client = IppBookletTests.CreateClient(twoSided ? IppBookletTests.TwoSided(attributes) : attributes, []);
		IppPrinter printer = IppBookletTests.CreatePrinter(client, hasRasterizer ? new QuadrantRasterizer(pageCount: 1) : null, ["application/pdf", "image/pwg-raster"]);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expected, capabilities.SupportsBooklet);
	}

	[Fact]
	public void GivenAnyIppPrinterWhenItsAppliedOptionsAreReadThenTheyIncludeBooklet()
	{
		// Arrange
		IPrinter printer = IppBookletTests.CreatePrinter(new FakeIppClient(), rasterizer: null, formats: null);

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		Assert.True(applied.HasFlag(PrintOptionKinds.Booklet), applied.ToString());
	}

	/// <summary>
	/// Makes a printer's description listing <c>imposition-template-supported</c>.
	/// </summary>
	/// <param name="templates">The values; none for a printer that lists none.</param>
	/// <returns>The attributes.</returns>
	private static PrinterDescriptionAttributes Listing(params string[] templates)
	{
		return templates.Length == 0
			? new PrinterDescriptionAttributes()
			: new PrinterDescriptionAttributes
			{
				ImpositionTemplateSupported = new IppValue<ImpositionTemplate[]>(templates.Select(template => new ImpositionTemplate(template)).ToArray())
			};
	}

	/// <summary>
	/// Adds two-sided printing on both edges to a printer's description.
	/// </summary>
	/// <param name="attributes">The description.</param>
	/// <returns>The same description, which lists <c>sides-supported</c>.</returns>
	private static PrinterDescriptionAttributes TwoSided(PrinterDescriptionAttributes attributes)
	{
		attributes.SidesSupported = new IppValue<Sides[]>([Sides.OneSided, Sides.TwoSidedLongEdge, Sides.TwoSidedShortEdge]);

		return attributes;
	}

	/// <summary>
	/// Creates a fake client with the printer under test.
	/// </summary>
	/// <param name="attributes">Its description attributes.</param>
	/// <param name="rasterAttributes">The attributes a raster job is planned from.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(PrinterDescriptionAttributes attributes, IReadOnlyList<IppAttribute> rasterAttributes)
	{
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppBookletTests.PrinterUri, attributes);
		client.SetAttributeList(IppBookletTests.PrinterUri, rasterAttributes);

		return client;
	}

	/// <summary>
	/// Creates the printer under test.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="rasterizer">The PDF rasteriser, or <see langword="null"/> for none.</param>
	/// <param name="formats">The formats the printer takes, or <see langword="null"/> when not known, as for CUPS.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client, QuadrantRasterizer? rasterizer, string[]? formats)
	{
		IppPrintContextBuilder builder = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard);

		if (rasterizer is not null)
		{
			builder.WithPdfRasterizer(rasterizer);
		}

		return new IppPrinter(builder.Build(), IppBookletTests.PrinterUri, new PrinterInfo { Id = "ipp:x", Name = "x" }, formats);
	}

	/// <summary>
	/// A stand-in PDF, which the quadrant rasteriser doesn't read.
	/// </summary>
	/// <returns>The content.</returns>
	private static PrintContent Pdf()
	{
		return PrintContent.FromPdf(new MemoryStream("%PDF-1.7"u8.ToArray()));
	}
}
