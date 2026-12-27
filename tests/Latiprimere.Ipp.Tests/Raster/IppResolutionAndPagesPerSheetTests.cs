using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Testing.Raster;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.Ipp.Tests.Raster;

/// <summary>
/// Resolution and pages per sheet over IPP and CUPS: what is sent, what is placed here, and what is refused
/// (ADR 0083).
/// </summary>
public sealed class IppResolutionAndPagesPerSheetTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://192.168.1.20:631/ipp/print"); // Printer under test

	[Fact]
	public async Task GivenPrinterThatPlacesFourPerSheetWhenAPdfIsSubmittedThenNumberUpIsSent()
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes { NumberUpSupported = IppResolutionAndPagesPerSheetTests.Counts(1, 2, 4) }, []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, ["application/pdf"]);

		// Act
		await printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { PagesPerSheet = 4 }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal("application/pdf", request.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Equal(4, request.JobTemplateAttributes?.NumberUp?.Value);
	}

	[Fact]
	public async Task GivenPrinterThatDoesntPlaceThreePerSheetWhenAPdfIsSubmittedThenItsPagesArePlacedHereAsRaster()
	{
		// Arrange: four pages, three to a sheet, to a printer that takes PDF and PWG raster but places 1, 2 or 4
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient
		(
			new PrinterDescriptionAttributes { NumberUpSupported = IppResolutionAndPagesPerSheetTests.Counts(1, 2, 4) },
			RasterJobPlannerTests.PwgAttributes("sgray_8")
		);
		QuadrantRasterizer rasterizer = new QuadrantRasterizer(pageCount: 4);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer, ["application/pdf", "image/pwg-raster"]);

		// Act
		await printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { PagesPerSheet = 3 }, TestContext.Current.CancellationToken);

		// Assert: two sheets, and nothing for the printer to place again
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal("image/pwg-raster", request.OperationAttributes?.DocumentFormat?.Value.Value);
		Assert.Null(request.JobTemplateAttributes?.NumberUp);
		RasterDocument raster = RasterDocumentReader.Read(Assert.Single(client.ReceivedDocuments));
		Assert.Equal(2, raster.Pages.Count);
	}

	[Fact]
	public async Task GivenPrinterThatPlacesNoneWhenAPdfIsSubmittedWithoutARasteriserThenThrowsNotSupportedBeforeSending()
	{
		// Arrange: a CUPS queue, whose formats aren't known, listing 1 only
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes { NumberUpSupported = IppResolutionAndPagesPerSheetTests.Counts(1) }, []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, formats: null);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { PagesPerSheet = 2 }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("ipp://192.168.1.20:631/ipp/print", exception.Message, StringComparison.Ordinal);
		Assert.Contains("places: 1.", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenRawDataWhenSubmittedWithTwoPerSheetThenThrowsNotSupportedBeforeAsking()
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes(), []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, formats: null);
		using MemoryStream data = new MemoryStream([0x1B, 0x40]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromRaw(data), new PrintOptions { PagesPerSheet = 2 }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Null(client.LastPrintJobRequest);
		Assert.Empty(client.GetPrinterAttributesRequests);
	}

	[Fact]
	public async Task GivenListedResolutionWhenAPdfIsSubmittedThenPrinterResolutionIsSent()
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes { PrinterResolutionSupported = IppResolutionAndPagesPerSheetTests.Resolutions(300, 600) }, []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, ["application/pdf"]);

		// Act
		await printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { Resolution = PrintResolution.Symmetric(600) }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Resolution sent = Assert.NotNull(request.JobTemplateAttributes?.PrinterResolution).Value;
		Assert.Equal((600, 600, ResolutionUnit.DotsPerInch), (sent.Width, sent.Height, sent.Units));
	}

	[Fact]
	public async Task GivenResolutionThePrinterDoesntListWhenSubmittedThenThrowsNotSupportedListingWhatItDoes()
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes { PrinterResolutionSupported = IppResolutionAndPagesPerSheetTests.Resolutions(300, 600) }, []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, ["application/pdf"]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { Resolution = new PrintResolution(600, 1200) }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("600x1200", exception.Message, StringComparison.Ordinal);
		Assert.Contains("300, 600", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenPrinterThatListsNoResolutionsWhenSubmittedWithOneThenItIsSentForThePrinterToDecide()
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes(), []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, formats: null);

		// Act
		await printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { Resolution = PrintResolution.Symmetric(1200) }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal(1200, request.JobTemplateAttributes?.PrinterResolution?.Value.Width);
	}

	[Fact]
	public async Task GivenRasterPrinterWhenSubmittedAtAListedResolutionThenThePagesAreRenderedAtItAndItIsntSentAsAnAttribute()
	{
		// Arrange: PWG raster at 300 and 600
		List<IppAttribute> attributes = RasterJobPlannerTests.PwgAttributes("sgray_8");
		attributes.Add(new IppAttribute(Tag.Resolution, string.Empty, new Resolution(600, 600, ResolutionUnit.DotsPerInch)));
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes(), attributes);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, new QuadrantRasterizer(pageCount: 1), ["image/pwg-raster"]);

		// Act
		await printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { Resolution = PrintResolution.Symmetric(300) }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Null(request.JobTemplateAttributes?.PrinterResolution);
		RasterDocument raster = RasterDocumentReader.Read(Assert.Single(client.ReceivedDocuments));
		Assert.Equal(300, Assert.Single(raster.Pages).DpiX);
	}

	[Theory]
	[InlineData(600, null, "doesn't list")]
	[InlineData(300, 200, "above")]
	public async Task GivenRasterPrinterWhenSubmittedAtAResolutionItCantTakeThenThrowsNotSupportedBeforeSending(int dpi, int? maxRenderDpi, string reason)
	{
		// Arrange: PWG raster at 300 only
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes(), RasterJobPlannerTests.PwgAttributes("sgray_8"));
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, new QuadrantRasterizer(pageCount: 1), ["image/pwg-raster"], maxRenderDpi);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppResolutionAndPagesPerSheetTests.Pdf(), new PrintOptions { Resolution = PrintResolution.Symmetric(dpi) }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData("ipp:number-up", "2")]
	[InlineData("ipp:printer-resolution", "600dpi")]
	public void GivenTheTypedOptionAndTheVendorKeyForItWhenAttributesAreMadeThenTheKeyIsRefused(string key, string value)
	{
		// Arrange
		PrintOptions options = new PrintOptions
		{
			PagesPerSheet = 2,
			Resolution    = PrintResolution.Symmetric(600),
			VendorOptions = new Dictionary<string, string> { [key] = value }
		};

		PrintJobRequest request = new PrintJobRequest { JobTemplateAttributes = IppJobTemplateMapper.ToJobTemplateAttributes(options) };

		// Act
		Func<IppVendorAttributes> map = () => IppVendorAttributeMapper.ToAttributes(options.VendorOptions, IppVendorAttributeMapper.NetworkPrefixes, request);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(map);
		Assert.Contains(key, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAPrintersAttributesWhenToCapabilitiesThenResolutionsAndPagesPerSheetAreRead()
	{
		// Arrange: one resolution in dots per centimetre, and pages per sheet as a range
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			PrinterResolutionSupported = new IppValue<Resolution[]>
			([
				new Resolution(600, 600, ResolutionUnit.DotsPerInch),
				new Resolution(118, 118, ResolutionUnit.DotsPerCm),
				new Resolution(600, 1200, ResolutionUnit.DotsPerInch),
				new Resolution(600, 600, ResolutionUnit.DotsPerInch),
			]),
			PrinterResolutionDefault = new IppValue<Resolution>(new Resolution(600, 600, ResolutionUnit.DotsPerInch)),
			NumberUpSupported = new IppValue<IppRange[]>([new IppRange(1, 4), new IppRange(9, 9), new IppRange(100, 200)])
		};

		// Act
		PrinterCapabilities capabilities = IppCapabilitiesMapper.ToCapabilities(attributes);

		// Assert: 118 dots per centimetre is 300 dots per inch
		Assert.Equal([PrintResolution.Symmetric(300), PrintResolution.Symmetric(600), new PrintResolution(600, 1200)], capabilities.Resolutions);
		Assert.Equal(PrintResolution.Symmetric(600), capabilities.DefaultResolution);
		Assert.Equal([1, 2, 3, 4, 9, 100], capabilities.PagesPerSheet);
	}

	[Theory]
	[InlineData(true, 100)]
	[InlineData(false, null)]
	public async Task GivenPrinterWhenItsCapabilitiesAreReadThenAnyCountWorksOnlyWhereThePagesCanBePlacedHere(bool hasRasterizer, int? expected)
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes(), []);
		IppPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter
		(
			client,
			hasRasterizer ? new QuadrantRasterizer(pageCount: 1) : null,
			["application/pdf", "image/pwg-raster"]
		);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expected, capabilities.MaxPagesPerSheet);
	}

	[Fact]
	public void GivenAnyIppPrinterWhenItsAppliedOptionsAreReadThenTheyIncludeResolutionAndPagesPerSheet()
	{
		// Arrange
		FakeIppClient client = IppResolutionAndPagesPerSheetTests.CreateClient(new PrinterDescriptionAttributes(), []);
		IPrinter printer = IppResolutionAndPagesPerSheetTests.CreatePrinter(client, rasterizer: null, formats: null);

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		Assert.True(applied.HasFlag(PrintOptionKinds.Resolution | PrintOptionKinds.PagesPerSheet), applied.ToString());
	}

	/// <summary>
	/// Makes <c>number-up-supported</c> as single counts.
	/// </summary>
	/// <param name="counts">The counts.</param>
	/// <returns>The attribute's value.</returns>
	private static IppValue<IppRange[]> Counts(params int[] counts)
	{
		return new IppValue<IppRange[]>(counts.Select(count => new IppRange(count, count)).ToArray());
	}

	/// <summary>
	/// Makes <c>printer-resolution-supported</c>, the same each way.
	/// </summary>
	/// <param name="dpis">The resolutions, in dots per inch.</param>
	/// <returns>The attribute's value.</returns>
	private static IppValue<Resolution[]> Resolutions(params int[] dpis)
	{
		return new IppValue<Resolution[]>(dpis.Select(dpi => new Resolution(dpi, dpi, ResolutionUnit.DotsPerInch)).ToArray());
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
		client.AddPrinter(IppResolutionAndPagesPerSheetTests.PrinterUri, attributes);
		client.SetAttributeList(IppResolutionAndPagesPerSheetTests.PrinterUri, rasterAttributes);

		return client;
	}

	/// <summary>
	/// Creates the printer under test.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="rasterizer">The PDF rasteriser, or <see langword="null"/> for none.</param>
	/// <param name="formats">The formats the printer takes, or <see langword="null"/> when not known, as for CUPS.</param>
	/// <param name="maxRenderDpi">The raster resolution limit, or <see langword="null"/>.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client, QuadrantRasterizer? rasterizer, string[]? formats, int? maxRenderDpi = null)
	{
		IppPrintContextBuilder builder = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard);

		if (rasterizer is not null)
		{
			builder.WithPdfRasterizer(rasterizer);
		}

		if (maxRenderDpi is not null)
		{
			builder.WithMaxRenderDpi(maxRenderDpi.Value);
		}

		return new IppPrinter(builder.Build(), IppResolutionAndPagesPerSheetTests.PrinterUri, new PrinterInfo { Id = "ipp:x", Name = "x" }, formats);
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
