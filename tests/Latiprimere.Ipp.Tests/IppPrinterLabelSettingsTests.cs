using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;
using Xunit;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// A label printer's darkness, print speed and media tracking, sent to IPP printers, and refused before anything is
/// sent where the printer would ignore them (ADR 0084).
/// </summary>
public sealed class IppPrinterLabelSettingsTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://192.168.1.30:631/ipp/print"); // The label printer

	[Fact]
	public void GivenListedSpeedsWhenSpeedsAroundTheirEdgesAreCheckedThenTheCapabilityAndTheJobsCheckAgree()
	{
		// Arrange — every thousandth around both ends of two ranges, so a caller who checks PrintSpeeds first is never
		// refused, nor told no for a speed the printer would be sent
		IppLabelSettings label = new IppLabelSettings { SpeedsListed = [(101, 20000), (2540, 2540)] };
		IReadOnlyList<PrintSpeedRange> listed = label.ListPrintSpeeds();
		double[] speeds = new[] { 1.01, 200.0, 25.4 }
			.SelectMany(edge => Enumerable.Range(-20, 41).Select(step => Math.Round(edge + (step / 1000.0), 4)))
			.Where(speed => speed is >= 0.01 and <= 10000)
			.ToArray();

		// Act
		string[] disagreements = speeds
			.Where(speed => listed.Any(range => range.Contains(speed)) != (label.FindRefusal(new PrintOptions { PrintSpeed = speed }, "ipp://printer") is null))
			.Select(speed => speed.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture))
			.ToArray();

		// Assert
		Assert.Empty(disagreements);
	}

	[Fact]
	public async Task GivenALabelPrinterWhenAJobSetsDarknessAndSpeedThenTheyGoAsJobAttributesInHundredths()
	{
		// Arrange
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(IppPrinterLabelSettingsTests.Lprint());
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act — two inches a second
		await printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), new PrintOptions { Darkness = -20, PrintSpeed = 50.8 }, TestContext.Current.CancellationToken);

		// Assert — print-speed is in hundredths of a millimetre per second (OL-1); Validate-Job carries them too
		IppVendorAttributes sent = client.LastVendorAttributes!;
		Assert.Equal(-20, Assert.Single(sent.Job, attribute => attribute.Name == "print-darkness").Value);
		Assert.Equal(5080, Assert.Single(sent.Job, attribute => attribute.Name == "print-speed").Value);
		Assert.Empty(sent.MediaColMembers);
		Assert.Contains(client.LastValidateJobVendorAttributes!.Job, attribute => attribute.Name == "print-speed");
	}

	[Theory]
	[InlineData(MediaTracking.Gap, "gap")]
	[InlineData(MediaTracking.Mark, "mark")]
	[InlineData(MediaTracking.Continuous, "continuous")]
	public async Task GivenALabelPrinterWhenAJobSetsMediaTrackingThenMediaColIsSentToCarryIt(MediaTracking tracking, string keyword)
	{
		// Arrange (provided by InlineData above)
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(IppPrinterLabelSettingsTests.Lprint());
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), new PrintOptions { MediaTracking = tracking }, TestContext.Current.CancellationToken);

		// Assert — the member's name, then its value, for the adapter to put inside media-col
		Assert.NotNull(client.LastPrintJobRequest!.JobTemplateAttributes?.MediaCol);
		Assert.Null(client.LastPrintJobRequest.JobTemplateAttributes?.Media);
		IppVendorAttributes sent = client.LastVendorAttributes!;
		Assert.Equal([(Tag.MemberAttrName, "media-tracking"), (Tag.Keyword, keyword)], sent.MediaColMembers.Select(attribute => (attribute.Tag, (string)attribute.Value)));
		Assert.DoesNotContain(sent.Job, attribute => attribute.Name == "media-tracking");
	}

	[Theory]
	[InlineData(nameof(PrintOptions.Darkness))]
	[InlineData(nameof(PrintOptions.PrintSpeed))]
	[InlineData(nameof(PrintOptions.MediaTracking))]
	public async Task GivenAPrinterThatListsNoLabelSettingsWhenAJobSetsOneThenNotSupportedBeforeAnythingIsSent(string setting)
	{
		// Arrange — an office printer, which would print as it is set up
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient([]);
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), IppPrinterLabelSettingsTests.Setting(setting), TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains(setting, exception.Message, StringComparison.Ordinal);
		Assert.Contains("192.168.1.30", exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ValidateJobRequests);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData(25.39)]  // Below its slowest, an inch a second
	[InlineData(304.9)]  // Above its fastest, twelve
	public async Task GivenALabelPrinterWhenASpeedOutsideItsRangeIsAskedForThenNotSupportedBeforeAnythingIsSent(double speed)
	{
		// Arrange (provided by InlineData above)
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(IppPrinterLabelSettingsTests.Lprint());
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), new PrintOptions { PrintSpeed = speed }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("PrintSpeeds", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenALabelPrinterWhenAMediaTrackingItDoesntListIsAskedForThenNotSupported()
	{
		// Arrange — it finds gaps and marks, not webs
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(IppPrinterLabelSettingsTests.Lprint());
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), new PrintOptions { MediaTracking = MediaTracking.Web }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("Web", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData("ipp:print-darkness", nameof(PrintOptions.Darkness))]
	[InlineData("ipp:print-speed", nameof(PrintOptions.PrintSpeed))]
	public async Task GivenALabelSettingAndItsVendorOptionWhenSubmittedThenRefusedAsSetTwice(string key, string setting)
	{
		// Arrange (provided by InlineData above)
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(IppPrinterLabelSettingsTests.Lprint());
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);
		PrintOptions options = IppPrinterLabelSettingsTests.Setting(setting) with { VendorOptions = new Dictionary<string, string> { [key] = "10" } };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), options, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Contains(key, exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenALabelPrinterWhenItsCapabilitiesAreReadThenItsLabelSettingsAreListedAndNotAsVendorOptions()
	{
		// Arrange — a single speed beside a range, as print-speed-supported may list them
		List<IppAttribute> listed = IppPrinterLabelSettingsTests.Lprint();
		listed.Add(new IppAttribute(Tag.Integer, "print-speed-supported", 38100));
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(listed);
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(60, capabilities.DarknessLevels);
		Assert.Equal(
			[new PrintSpeedRange { MinMillimetersPerSecond = 25.4, MaxMillimetersPerSecond = 304.8 }, new PrintSpeedRange { MinMillimetersPerSecond = 381, MaxMillimetersPerSecond = 381 }],
			capabilities.PrintSpeeds);
		Assert.Equal([MediaTracking.Continuous, MediaTracking.Gap, MediaTracking.Mark], capabilities.MediaTrackings);
		Assert.DoesNotContain(capabilities.VendorOptions, option => option.Key is "ipp:print-darkness" or "ipp:print-speed" or "ipp:media-tracking");
	}

	[Theory]
	[InlineData(0, 20000, 0.01, 200.0)]  // From standstill: listed from the slowest speed that can be sent
	[InlineData(-5, 100, 0.01, 1.0)]     // Below it, which no printer should list, read the same way
	[InlineData(1, 1, 0.01, 0.01)]
	public async Task GivenASpeedRangeFromZeroWhenItsCapabilitiesAreReadThenItIsListedFromTheSlowestSpeedSent(int lower, int upper, double min, double max)
	{
		// Arrange (provided by InlineData above)
		List<IppAttribute> listed = [new IppAttribute(Tag.RangeOfInteger, "print-speed-supported", new IppRange(lower, upper))];
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(listed);
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([new PrintSpeedRange { MinMillimetersPerSecond = min, MaxMillimetersPerSecond = max }], capabilities.PrintSpeeds);
	}

	[Fact]
	public async Task GivenASpeedRangeFromZeroWhenAJobSetsASpeedInsideItThenItIsSent()
	{
		// Arrange — the printer takes any speed up to 200 mm/s
		List<IppAttribute> listed = [new IppAttribute(Tag.RangeOfInteger, "print-speed-supported", new IppRange(0, 20000))];
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(listed);
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterLabelSettingsTests.Document(), new PrintOptions { PrintSpeed = 50.8 }, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(-10, -1)]
	public async Task GivenASpeedRangeWithNoSpeedAboveZeroWhenItsCapabilitiesAreReadThenItIsntListed(int lower, int upper)
	{
		// Arrange — no speed Latiprimere could send (provided by InlineData above)
		List<IppAttribute> listed = [new IppAttribute(Tag.RangeOfInteger, "print-speed-supported", new IppRange(lower, upper))];
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient(listed);
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(capabilities.PrintSpeeds);
	}

	[Fact]
	public async Task GivenAnOfficePrinterWhenItsCapabilitiesAreReadThenNoLabelSettingIsListed()
	{
		// Arrange
		FakeIppClient client = IppPrinterLabelSettingsTests.CreateClient([]);
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(capabilities.DarknessLevels);
		Assert.Empty(capabilities.PrintSpeeds);
		Assert.Empty(capabilities.MediaTrackings);
	}

	[Fact]
	public void GivenAnIppPrinterWhenItsAppliedOptionsAreReadThenTheyIncludeTheLabelSettings()
	{
		// Arrange
		IppPrinter printer = IppPrinterLabelSettingsTests.CreatePrinter(IppPrinterLabelSettingsTests.CreateClient([]));

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		PrintOptionKinds label = PrintOptionKinds.Darkness | PrintOptionKinds.PrintSpeed | PrintOptionKinds.MediaTracking;
		Assert.Equal(label, applied & label);
	}

	[Fact]
	public async Task GivenMediaColWithASizeAndATrayWhenTheTrackingIsAddedThenItIsEncodedInsideTheOuterCollection()
	{
		// Arrange — media-col as SharpIppNext writes it, with media-size a collection inside it
		PrintJobRequest request = new PrintJobRequest
		{
			OperationAttributes = new PrintJobOperationAttributes { PrinterUri = IppPrinterLabelSettingsTests.PrinterUri },
			Document = new MemoryStream([1, 2, 3]),
			JobTemplateAttributes = new JobTemplateAttributes
			{
				MediaCol = new IppValue<MediaCol>(IppJobTemplateMapper.ToMediaCol(new InputTray { Id = "main-roll", Name = "Roll" }, MediaSize.Custom(100, 150)))
			}
		};

		IppVendorAttributes members = IppLabelSettings.ToAttributes(new PrintOptions { MediaTracking = MediaTracking.Gap, Darkness = 10 });
		using SharpIppClient client = new SharpIppClient();
		IIppRequestMessage raw = client.CreateRawRequest(request);

		// Act — encoded and read back as a printer would
		SharpIppClientAdapter.AddVendorAttributes(raw, members);
		List<IppAttribute> read = await IppPrinterLabelSettingsTests.RoundTripAsync(raw);

		// Assert — the member comes after media-size's collection ends and before media-col's does
		int start = read.FindIndex(attribute => attribute.Tag == Tag.BegCollection && attribute.Name == "media-col");
		int member = read.FindIndex(attribute => attribute.Tag == Tag.MemberAttrName && (attribute.Value as string) == "media-tracking");
		int end = IppPrinterLabelSettingsTests.FindEnd(read, start);
		int size = read.FindIndex(attribute => attribute.Tag == Tag.MemberAttrName && (attribute.Value as string) == "media-size");
		Assert.InRange(member, IppPrinterLabelSettingsTests.FindEnd(read, size + 1) + 1, end - 2);
		Assert.Equal("gap", read[member + 1].Value);
		Assert.Contains(read.Skip(end), attribute => attribute.Name == "print-darkness" && (int)attribute.Value == 10);
	}

	[Fact]
	public async Task GivenNoMediaColWhenTheTrackingIsAddedThenACollectionOfItsOwnIsEncoded()
	{
		// Arrange
		PrintJobRequest request = new PrintJobRequest
		{
			OperationAttributes = new PrintJobOperationAttributes { PrinterUri = IppPrinterLabelSettingsTests.PrinterUri },
			Document = new MemoryStream([1, 2, 3]),
			JobTemplateAttributes = new JobTemplateAttributes { Copies = 1 }
		};

		using SharpIppClient client = new SharpIppClient();
		IIppRequestMessage raw = client.CreateRawRequest(request);

		// Act
		SharpIppClientAdapter.AddVendorAttributes(raw, IppLabelSettings.ToAttributes(new PrintOptions { MediaTracking = MediaTracking.Mark }));
		List<IppAttribute> read = await IppPrinterLabelSettingsTests.RoundTripAsync(raw);

		// Assert
		int start = read.FindIndex(attribute => attribute.Tag == Tag.BegCollection && attribute.Name == "media-col");
		Assert.True(start >= 0);
		Assert.Equal([Tag.MemberAttrName, Tag.Keyword, Tag.EndCollection], read.Skip(start + 1).Take(3).Select(attribute => attribute.Tag));
		Assert.Equal("mark", read[start + 2].Value);
	}

	/// <summary>
	/// Encodes a request and reads its job attributes back, as a printer would.
	/// </summary>
	/// <param name="raw">The request.</param>
	/// <returns>The job attributes read.</returns>
	private static async Task<List<IppAttribute>> RoundTripAsync(IIppRequestMessage raw)
	{
		IppProtocol protocol = new IppProtocol();
		using MemoryStream bytes = new MemoryStream();
		await protocol.WriteIppRequestAsync(raw, bytes, TestContext.Current.CancellationToken);
		bytes.Position = 0;
		IIppRequestMessage read = await protocol.ReadIppRequestAsync(bytes, TestContext.Current.CancellationToken);

		return read.JobAttributes.ToList();
	}

	/// <summary>
	/// Finds the end of the collection that starts at an index.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <param name="start">The collection's <c>begCollection</c>.</param>
	/// <returns>The index of its <c>endCollection</c>.</returns>
	private static int FindEnd(List<IppAttribute> attributes, int start)
	{
		Assert.Equal(Tag.BegCollection, attributes[start].Tag);
		int depth = 0;

		for (int index = start; index < attributes.Count; index++)
		{
			depth += attributes[index].Tag == Tag.BegCollection ? 1 : attributes[index].Tag == Tag.EndCollection ? -1 : 0;

			if (depth == 0)
			{
				return index;
			}
		}

		throw new InvalidOperationException("The collection doesn't end.");
	}

	/// <summary>
	/// Creates what LPrint's ZPL driver lists, as raw attributes: 30 darkness steps each way, one to twelve inches a
	/// second, and continuous, gap and mark tracking (OL-1).
	/// </summary>
	/// <returns>The attributes, to change in a test.</returns>
	private static List<IppAttribute> Lprint()
	{
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.Integer, "print-darkness-supported", 60),
			new IppAttribute(Tag.RangeOfInteger, "print-speed-supported", new IppRange(2540, 30480)),
		];

		attributes.AddRange(new[] { "continuous", "gap", "mark" }.Select(value => new IppAttribute(Tag.Keyword, "media-tracking-supported", value)));

		return attributes;
	}

	/// <summary>
	/// Makes options that set one label setting.
	/// </summary>
	/// <param name="setting">The setting's name.</param>
	/// <returns>The options.</returns>
	private static PrintOptions Setting(string setting)
	{
		return setting switch
		{
			nameof(PrintOptions.Darkness)   => new PrintOptions { Darkness = 10 },
			nameof(PrintOptions.PrintSpeed) => new PrintOptions { PrintSpeed = 101.6 },
			_                               => new PrintOptions { MediaTracking = MediaTracking.Gap },
		};
	}

	/// <summary>
	/// Creates a fake client on which the label printer lists the given raw attributes.
	/// </summary>
	/// <param name="listed">The attributes.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(IReadOnlyList<IppAttribute> listed)
	{
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterLabelSettingsTests.PrinterUri, new PrinterDescriptionAttributes());
		client.SetAttributeList(IppPrinterLabelSettingsTests.PrinterUri, listed);

		return client;
	}

	/// <summary>
	/// Creates a small raw document.
	/// </summary>
	/// <returns>The content.</returns>
	private static PrintContent Document()
	{
		return PrintContent.FromRaw(new MemoryStream("^XA^XZ"u8.ToArray()));
	}

	/// <summary>
	/// Creates the printer under test, listing Validate-Job.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client)
	{
		IppPrintContext context = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard)
			.WithValidateJobs(true)
			.Build();

		return new IppPrinter
		(
			context,
			IppPrinterLabelSettingsTests.PrinterUri,
			new PrinterInfo { Id = "ipp:labels", Name = "Labels" },
			["application/octet-stream", "application/pdf"],
			[IppOperation.PrintJob, IppOperation.ValidateJob]
		);
	}
}
