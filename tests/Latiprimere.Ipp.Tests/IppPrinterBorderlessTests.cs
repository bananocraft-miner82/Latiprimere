using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Ipp.Tests.Mapping;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Borderless jobs and one size's printable area on IPP printers and CUPS queues (ADR 0061).
/// </summary>
public sealed class IppPrinterBorderlessTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://office.local:631/ipp/print");

	private static readonly Latiprimere.MediaSize A4 = PwgMediaNames.ToMediaSize("iso_a4_210x297mm")!;

	private static readonly Latiprimere.MediaSize Photo = PwgMediaNames.ToMediaSize("na_index-4x6_4x6in")!;

	[Fact]
	public async Task GivenASizeThePrinterCantPrintToTheEdgeWhenSubmittedBorderlessThenThrowsNotSupportedNamingItBeforeSending()
	{
		// Arrange: A4 only with margins
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { MediaSize = IppPrinterBorderlessTests.A4, Borderless = true };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("iso_a4_210x297mm", exception.Message, StringComparison.Ordinal);
		Assert.Contains("Borderless", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
		Assert.Empty(client.ValidateJobRequests);
	}

	[Fact]
	public async Task GivenASizeThePrinterCanPrintToTheEdgeWhenSubmittedBorderlessThenMediaColHasZeroMargins()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { MediaSize = IppPrinterBorderlessTests.Photo, Borderless = true };

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		MediaCol mediaCol = Assert.NotNull(request.JobTemplateAttributes?.MediaCol).Value;
		Assert.Equal(10160, mediaCol.MediaSize?.Value.XDimension?.Value.Lower);
		Assert.Equal(0, mediaCol.MediaTopMargin?.Value);
		Assert.Equal(0, mediaCol.MediaRightMargin?.Value);
	}

	[Fact]
	public async Task GivenNoSizeWhenSubmittedBorderlessThenThePrintersDefaultPaperGoesWithTheMargins()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		client.SetAttributeList(IppPrinterBorderlessTests.PrinterUri, [new IppAttribute(Tag.Keyword, "media-default", "na_index-4x6_4x6in")]);
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Borderless = true }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		MediaCol mediaCol = Assert.NotNull(request.JobTemplateAttributes?.MediaCol).Value;
		Assert.Equal(15240, mediaCol.MediaSize?.Value.YDimension?.Value.Lower);
		Assert.Equal(0, mediaCol.MediaBottomMargin?.Value);
	}

	[Fact]
	public async Task GivenADefaultPaperWithoutASizeWhenSubmittedBorderlessThenTheMarginsGoAlone()
	{
		// Arrange: a roll's name gives no size, so the printer is left to use its own
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		client.SetAttributeList(IppPrinterBorderlessTests.PrinterUri, [new IppAttribute(Tag.Keyword, "media-default", "roll_current")]);
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Borderless = true }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		MediaCol mediaCol = Assert.NotNull(request.JobTemplateAttributes?.MediaCol).Value;
		Assert.Null(mediaCol.MediaSize);
		Assert.Equal(0, mediaCol.MediaLeftMargin?.Value);
	}

	[Fact]
	public async Task GivenAPrinterThatDoesntSayWhenSubmittedBorderlessThenTheJobIsSentForItToDecide()
	{
		// Arrange: no media-col-database, nor margins
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterBorderlessTests.PrinterUri, new PrinterDescriptionAttributes());
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { MediaSize = IppPrinterBorderlessTests.A4, Borderless = true };

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal(0, request.JobTemplateAttributes?.MediaCol?.Value.MediaTopMargin?.Value);
	}

	[Fact]
	public async Task GivenTwoBorderlessJobsWhenSubmittedThenThePrintersMarginsAreReadOnce()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		PrintOptions options = new PrintOptions { MediaSize = IppPrinterBorderlessTests.Photo, Borderless = true };

		// Act
		for (int job = 0; job < 2; job++)
		{
			using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
			await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);
		}

		// Assert: in a request of its own, allowed a large answer, and not among the others
		GetPrinterAttributesRequest request = Assert.Single(client.LargeAttributesRequests);
		Assert.Contains("media-col-database", request.OperationAttributes?.RequestedAttributes?.Value ?? []);
		Assert.DoesNotContain
		(
			client.GetPrinterAttributesRequests,
			other => other.OperationAttributes?.RequestedAttributes?.Value?.Contains("media-col-database") == true
		);
	}

	[Fact]
	public async Task GivenADatabaseWhenCapabilitiesAreReadThenTheyListTheAreasOfTheListedSizesFromARequestOfItsOwn()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, capabilities.PrintableAreas.Count);
		Assert.Same(capabilities.MediaSizes[0], capabilities.PrintableAreas[0].Size);
		Assert.False(capabilities.FindPrintableArea(IppPrinterBorderlessTests.A4)?.CanPrintBorderless);
		Assert.True(capabilities.FindPrintableArea(IppPrinterBorderlessTests.Photo)?.CanPrintBorderless);
		Assert.Single(client.LargeAttributesRequests);
		Assert.DoesNotContain
		(
			client.GetPrinterAttributesRequests,
			other => other.OperationAttributes?.RequestedAttributes?.Value?.Contains("media-col-database") == true
		);
	}

	[Fact]
	public async Task GivenADatabaseTooLargeEvenSoWhenCapabilitiesAreReadThenTheGeneralMarginsAreUsed()
	{
		// Arrange: the answer fails to parse partway, as SharpIppNext gives one past its limits
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient
		(
			attributes =>
			{
				attributes.MediaTopMarginSupported    = new IppValue<int[]>([0, 296]);
				attributes.MediaBottomMarginSupported = new IppValue<int[]>([0, 296]);
				attributes.MediaLeftMarginSupported   = new IppValue<int[]>([0, 296]);
				attributes.MediaRightMarginSupported  = new IppValue<int[]>([0, 296]);
			}
		);

		client.LargeAttributesFailureToThrow = new PrintException
		(
			"Unreadable.",
			new SharpIpp.Exceptions.IppResponseException("Failed to parse ipp response.", new ArgumentException("Maximum attribute limit of 100000 exceeded."), null!)
		);

		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert: the capabilities are still read, after asking for the general margins alone (the fake answers
		// every request with all it has, so which margins the areas came from is the mapper's tests' to show)
		Assert.NotEmpty(capabilities.PrintableAreas);
		Assert.Contains
		(
			client.GetPrinterAttributesRequests,
			request => request.OperationAttributes?.RequestedAttributes?.Value is ["media-top-margin-supported", ..]
		);
	}

	[Fact]
	public async Task GivenAPrinterThatCantBeReachedForItsMarginsWhenCapabilitiesAreReadThenTheyListNoAreas()
	{
		// Arrange: not an unreadable answer, so not one to fall back from; but the margins are an extra, as vendor
		// options are
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		client.LargeAttributesFailureToThrow = new PrintException("Could not connect.", new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused."));
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, capabilities.MediaSizes.Count);
		Assert.Empty(capabilities.PrintableAreas);
	}

	[Fact]
	public async Task GivenAPrinterThatRefusesTheDatabaseWhenCapabilitiesAreReadThenTheGeneralMarginsAreUsed()
	{
		// Arrange: an IPP client error, as from a printer that doesn't take one of the attributes asked for
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient
		(
			attributes =>
			{
				attributes.MediaTopMarginSupported    = new IppValue<int[]>([296]);
				attributes.MediaBottomMarginSupported = new IppValue<int[]>([296]);
				attributes.MediaLeftMarginSupported   = new IppValue<int[]>([296]);
				attributes.MediaRightMarginSupported  = new IppValue<int[]>([296]);
			}
		);

		client.LargeAttributesFailureToThrow = IppPrinterBorderlessTests.Refusal();
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, capabilities.PrintableAreas.Count);
		Assert.Contains
		(
			client.GetPrinterAttributesRequests,
			request => request.OperationAttributes?.RequestedAttributes?.Value is ["media-top-margin-supported", ..]
		);
	}

	[Fact]
	public async Task GivenAPrinterThatRefusesEveryMarginsRequestWhenCapabilitiesAreReadThenTheyListNoAreas()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		client.LargeAttributesFailureToThrow = IppPrinterBorderlessTests.Refusal();
		client.AttributesFailureFor = IppPrinterBorderlessTests.RefuseGeneralMargins;
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert: the rest of the capabilities are still read
		Assert.Equal(2, capabilities.MediaSizes.Count);
		Assert.Empty(capabilities.PrintableAreas);
	}

	[Fact]
	public async Task GivenAPrinterThatRefusesEveryMarginsRequestWhenSubmittedBorderlessTwiceThenTheJobsAreSentAndItIsAskedOnce()
	{
		// Arrange: the printer is left to decide, as one that doesn't say is
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		client.LargeAttributesFailureToThrow = IppPrinterBorderlessTests.Refusal();
		client.AttributesFailureFor = IppPrinterBorderlessTests.RefuseGeneralMargins;
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		PrintOptions options = new PrintOptions { MediaSize = IppPrinterBorderlessTests.A4, Borderless = true };

		// Act
		for (int job = 0; job < 2; job++)
		{
			using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
			await printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);
		}

		// Assert: the refusal is kept, as an answer is
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal(0, request.JobTemplateAttributes?.MediaCol?.Value.MediaTopMargin?.Value);
		Assert.Single(client.LargeAttributesRequests);
	}

	[Fact]
	public async Task GivenAPrinterThatAsksForAuthenticationForItsMarginsWhenSubmittedBorderlessThenThrowsPrintAuthenticationException()
	{
		// Arrange: a refusal for authentication isn't one to take as no margins
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		client.LargeAttributesFailureToThrow = new PrintAuthenticationException("Needs a password.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotAuthenticated };
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { MediaSize = IppPrinterBorderlessTests.A4, Borderless = true };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<PrintAuthenticationException>(submit);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenMarginsWiderThanThePaperWhenCapabilitiesAreReadThenThatSizeHasNoArea()
	{
		// Arrange: A4's sides add to 300 mm, wider than it is
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(21000, 29700, top: 423, bottom: 423, left: 15000, right: 15000),
			IppPrintableAreaMapperTests.Entry(10160, 15240, top: 330, bottom: 330, left: 330, right: 330)
		);

		attributes.MediaSupported = new IppValue<Media[]>([new Media("iso_a4_210x297mm", true), new Media("na_index-4x6_4x6in", true)]);
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterBorderlessTests.PrinterUri, attributes);
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		PrintableArea area = Assert.Single(capabilities.PrintableAreas);
		Assert.Equal("na_index-4x6_4x6in", area.Size.Name);
	}

	[Fact]
	public async Task GivenAPrinterWithADatabaseWhenASizesAreaIsReadThenItMatchesItsCapabilities()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		IppPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Act
		List<PrintableArea?> areas = [];

		foreach (Latiprimere.MediaSize size in capabilities.MediaSizes)
		{
			areas.Add(await ((IPrinter)printer).GetPrintableAreaAsync(size, TestContext.Current.CancellationToken));
		}

		PrintableArea? custom = await ((IPrinter)printer).GetPrintableAreaAsync(Latiprimere.MediaSize.Custom(50, 30), TestContext.Current.CancellationToken);

		// Assert: the same answer for each listed size, and none for a custom one
		Assert.Equal(capabilities.MediaSizes.Select(capabilities.FindPrintableArea), areas);
		Assert.True(areas.Single(area => area?.Size.Name == "na_index-4x6_4x6in")?.CanPrintBorderless);
		Assert.Null(custom);
	}

	[Fact]
	public async Task GivenAPrinterWhenSizesAreasAreReadThenOnlyTheMarginsAreAskedForOnce()
	{
		// Arrange
		FakeIppClient client = IppPrinterBorderlessTests.CreateClient();
		IPrinter printer = IppPrinterBorderlessTests.CreatePrinter(client);

		// Act
		PrintableArea? a4 = await printer.GetPrintableAreaAsync(IppPrinterBorderlessTests.A4, TestContext.Current.CancellationToken);
		PrintableArea? photo = await printer.GetPrintableAreaAsync(IppPrinterBorderlessTests.Photo, TestContext.Current.CancellationToken);

		// Assert: one request, for the margins and the sizes, and none for the capabilities or vendor options
		Assert.False(a4?.CanPrintBorderless);
		Assert.True(photo?.CanPrintBorderless);
		GetPrinterAttributesRequest request = Assert.Single(client.LargeAttributesRequests);
		Assert.Contains("media-supported", request.OperationAttributes?.RequestedAttributes?.Value ?? []);
		Assert.Empty(client.GetPrinterAttributesRequests);
		Assert.Equal(0, client.AttributeListRequestCount);
	}

	/// <summary>
	/// Makes the IPP client error a printer answers a request it doesn't take with.
	/// </summary>
	/// <returns>The refusal.</returns>
	private static PrintException Refusal()
	{
		return new PrintException("Refused.") { NativeErrorCode = (int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported };
	}

	/// <summary>
	/// Refuses the request for the general margins alone.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <returns>The refusal, or <see langword="null"/> for any other request.</returns>
	private static PrintException? RefuseGeneralMargins(GetPrinterAttributesRequest request)
	{
		return request.OperationAttributes?.RequestedAttributes?.Value is ["media-top-margin-supported", ..]
			? IppPrinterBorderlessTests.Refusal()
			: null;
	}

	/// <summary>
	/// Makes a client whose printer lists A4 with margins, and 4x6 inches with and without.
	/// </summary>
	/// <param name="change">Changes the printer's attributes before they are added, or <see langword="null"/>.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(Action<PrinterDescriptionAttributes>? change = null)
	{
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(21000, 29700, top: 423, bottom: 423, left: 423, right: 423),
			IppPrintableAreaMapperTests.Entry(10160, 15240, top: 0, bottom: 0, left: 0, right: 0),
			IppPrintableAreaMapperTests.Entry(10160, 15240, top: 330, bottom: 330, left: 330, right: 330)
		);

		attributes.MediaSupported = new IppValue<Media[]>([new Media("iso_a4_210x297mm", true), new Media("na_index-4x6_4x6in", true)]);
		change?.Invoke(attributes);

		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterBorderlessTests.PrinterUri, attributes);

		return client;
	}

	/// <summary>
	/// Creates the printer under test.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client)
	{
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();
		PrinterInfo info = new PrinterInfo { Id = "ipp:office", Name = "Office" };

		return new IppPrinter(context, IppPrinterBorderlessTests.PrinterUri, info, supportedFormats: null);
	}
}
