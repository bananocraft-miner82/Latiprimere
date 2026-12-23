using System.Text;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// A PIN, accounting, banner pages and what the pages hold, sent to IPP printers and CUPS queues, and refused before
/// anything is sent where the printer would ignore them (ADR 0084).
/// </summary>
public sealed class IppPrinterOfficeSettingsTests
{
	private const string Pin = "4711";                                                     // The job's PIN
	private static readonly Uri SecureUri = new Uri("ipps://192.168.1.20:631/ipp/print"); // The printer, over IPPS
	private static readonly Uri PlainUri = new Uri("ipp://192.168.1.20:631/ipp/print");   // The same, over plain IPP

	[Fact]
	public async Task GivenAPrinterThatTakesAPinWhenAJobHasOneThenItGoesAsAnOperationAttributeUnhashed()
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { ReleasePin = IppPrinterOfficeSettingsTests.Pin }, TestContext.Current.CancellationToken);

		// Assert — PWG 5100.11 makes both operation attributes, which SharpIppNext's typed request would put among the
		// job's; Validate-Job carries them too, so the check matches the job
		IppVendorAttributes sent = client.LastVendorAttributes!;
		IppAttribute password = Assert.Single(sent.Operation, attribute => attribute.Name == "job-password");
		Assert.Equal(Tag.OctetStringWithAnUnspecifiedFormat, password.Tag);
		Assert.Equal(IppPrinterOfficeSettingsTests.Pin, Encoding.UTF8.GetString((byte[])password.Value));
		Assert.Contains(sent.Operation, attribute => attribute.Name == "job-password-encryption" && (string)attribute.Value == "none");
		Assert.DoesNotContain(sent.Job, attribute => attribute.Name.StartsWith("job-password", StringComparison.Ordinal));
		Assert.Null(client.LastPrintJobRequest!.JobTemplateAttributes?.JobPassword);
		Assert.Contains(client.LastValidateJobVendorAttributes!.Operation, attribute => attribute.Name == "job-password");
	}

	[Fact]
	public async Task GivenAPrinterThatTakesNoPinWhenAJobHasOneThenNotSupportedBeforeAnythingIsSent()
	{
		// Arrange — it would ignore the PIN and print at once, for anyone to collect
		List<IppAttribute> office = IppPrinterOfficeSettingsTests.AbleOffice();
		office.RemoveAll(attribute => attribute.Name == "job-password-supported");
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { ReleasePin = IppPrinterOfficeSettingsTests.Pin }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("ReleasePin", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain(IppPrinterOfficeSettingsTests.Pin, exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ValidateJobRequests);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData("123456789", typeof(NotSupportedException))]   // Longer than its 8
	[InlineData("12a4", typeof(ArgumentException))]           // Not digits, which its panel can't type
	public async Task GivenAPrinterOfDigitPinsWhenAPinItCantTakeIsGivenThenRefusedBeforeAnythingIsSent(string pin, Type expected)
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { ReleasePin = pin }, TestContext.Current.CancellationToken);

		// Assert
		Exception exception = await Assert.ThrowsAnyAsync<Exception>(submit);
		Assert.IsAssignableFrom(expected, exception);
		Assert.DoesNotContain(pin, exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenPlainIppWhenAJobHasAPinThenRefusedNamingTheSettingBeforeAnythingIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice(), IppPrinterOfficeSettingsTests.PlainUri);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client, IppPrinterOfficeSettingsTests.PlainUri);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { ReleasePin = IppPrinterOfficeSettingsTests.Pin }, TestContext.Current.CancellationToken);

		// Assert (D2): as for the vendor option, only over a protected connection unless allowed
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains("PrintOptions.ReleasePin", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain(IppPrinterOfficeSettingsTests.Pin, exception.Message, StringComparison.Ordinal);
		Assert.Empty(client.ValidateJobRequests);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenPlainIppAllowedWhenAJobHasAPinThenItIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice(), IppPrinterOfficeSettingsTests.PlainUri);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client, IppPrinterOfficeSettingsTests.PlainUri, context => context with { AllowsJobPasswordOverPlainIpp = true });

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { ReleasePin = IppPrinterOfficeSettingsTests.Pin }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains(client.LastVendorAttributes!.Operation, attribute => attribute.Name == "job-password");
	}

	[Fact]
	public async Task GivenAPinAndTheVendorOptionWhenSubmittedThenRefusedAsSetTwice()
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		PrintOptions options = new PrintOptions
		{
			ReleasePin    = IppPrinterOfficeSettingsTests.Pin,
			VendorOptions = new Dictionary<string, string> { ["ipp:job-password"] = "octetString:9999" }
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), options, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Contains("ipp:job-password", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenAPrinterThatTakesAccountsWhenAJobHasThemThenTheyGoAsNamesInTheJobGroup()
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { AccountId = "sales-0042", AccountingUserId = "pat" }, TestContext.Current.CancellationToken);

		// Assert — a leading zero kept, as a name
		IReadOnlyList<IppAttribute> job = client.LastVendorAttributes!.Job;
		Assert.Contains(job, attribute => attribute is { Name: "job-account-id", Tag: Tag.NameWithoutLanguage } && (string)attribute.Value == "sales-0042");
		Assert.Contains(job, attribute => attribute is { Name: "job-accounting-user-id", Tag: Tag.NameWithoutLanguage } && (string)attribute.Value == "pat");
	}

	[Fact]
	public async Task GivenAPrinterThatTakesNoAccountWhenAJobHasOneThenNotSupportedBeforeAnythingIsSent()
	{
		// Arrange — it would be charged to no one
		List<IppAttribute> office = IppPrinterOfficeSettingsTests.AbleOffice();
		office.RemoveAll(attribute => attribute.Name == "job-account-id-supported");
		office.Add(new IppAttribute(Tag.Boolean, "job-account-id-supported", false));
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { AccountId = "sales" }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("AccountId", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData(BannerPages.None, "none")]
	[InlineData(BannerPages.Start, "job-start-sheet")]
	[InlineData(BannerPages.End, "job-end-sheet")]
	[InlineData(BannerPages.Both, "job-both-sheets")]
	public async Task GivenAnIppPrinterWhenBannerPagesAreAskedForThenOneKeywordIsSent(BannerPages banner, string keyword)
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = banner }, TestContext.Current.CancellationToken);

		// Assert
		IppAttribute sheets = Assert.Single(client.LastVendorAttributes!.Job, attribute => attribute.Name == "job-sheets");
		Assert.Equal(Tag.Keyword, sheets.Tag);
		Assert.Equal(keyword, sheets.Value);
	}

	[Fact]
	public async Task GivenAPrinterOfTheOlderSpellingWhenBothBannersAreAskedForThenItsSpellingIsSent()
	{
		// Arrange — PWG 5100.3 spells it job-both-sheet
		List<IppAttribute> office = IppPrinterOfficeSettingsTests.AbleOffice();
		office.RemoveAll(attribute => attribute.Name == "job-sheets-supported");
		office.Add(new IppAttribute(Tag.Keyword, "job-sheets-supported", "none"));
		office.Add(new IppAttribute(Tag.Keyword, "job-sheets-supported", "job-both-sheet"));
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = BannerPages.Both }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("job-both-sheet", Assert.Single(client.LastVendorAttributes!.Job, attribute => attribute.Name == "job-sheets").Value);
	}

	[Fact]
	public async Task GivenAPrinterOfStandardOnlyWhenEndBannerIsAskedForThenNotSupported()
	{
		// Arrange — RFC 8011's standard banner goes before the job, so it can't give one at the end
		List<IppAttribute> office = IppPrinterOfficeSettingsTests.AbleOffice();
		office.RemoveAll(attribute => attribute.Name == "job-sheets-supported");
		office.Add(new IppAttribute(Tag.Keyword, "job-sheets-supported", "none"));
		office.Add(new IppAttribute(Tag.Keyword, "job-sheets-supported", "standard"));
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = BannerPages.End }, TestContext.Current.CancellationToken);
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = BannerPages.Start }, TestContext.Current.CancellationToken);
		IppAttribute start = Assert.Single(client.LastVendorAttributes!.Job, attribute => attribute.Name == "job-sheets");

		// Assert
		Assert.Equal("standard", start.Value);
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("End", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(BannerPages.None, "none", "none")]
	[InlineData(BannerPages.Start, "standard", "none")]
	[InlineData(BannerPages.End, "none", "standard")]
	[InlineData(BannerPages.Both, "standard", "standard")]
	public async Task GivenACupsQueueWhenBannerPagesAreAskedForThenTwoNamesAreSent(BannerPages banner, string start, string end)
	{
		// Arrange — CUPS takes a start and an end banner, by name, and lists its banners as names
		List<IppAttribute> office =
		[
			new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "none"),
			new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "standard"),
			new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "classified"),
		];

		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client, adjust: context => context with { IsCups = true });

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = banner }, TestContext.Current.CancellationToken);

		// Assert
		IppAttribute[] sheets = client.LastVendorAttributes!.Job.Where(attribute => attribute.Name == "job-sheets").ToArray();
		Assert.Equal([start, end], sheets.Select(attribute => (string)attribute.Value));
		Assert.All(sheets, attribute => Assert.Equal(Tag.NameWithoutLanguage, attribute.Tag));
	}

	[Theory]
	[InlineData(BannerPages.None, "none", "none")]
	[InlineData(BannerPages.Start, "standard", "none")]
	[InlineData(BannerPages.End, "none", "standard")]
	[InlineData(BannerPages.Both, "standard", "standard")]
	public async Task GivenACupsQueueReachedAsAPlainIppPrinterWhenBannerPagesAreAskedForThenTwoNamesAreSent(BannerPages banner, string start, string end)
	{
		// Arrange — ipp://host:631/printers/x, with no CUPS factory to say so, but CUPS's own printer-type
		// (S-03 of the ADR 0084 audit)
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.CupsOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = banner }, TestContext.Current.CancellationToken);

		// Assert
		IppAttribute[] sheets = client.LastVendorAttributes!.Job.Where(attribute => attribute.Name == "job-sheets").ToArray();
		Assert.Equal([start, end], sheets.Select(attribute => (string)attribute.Value));
		Assert.All(sheets, attribute => Assert.Equal(Tag.NameWithoutLanguage, attribute.Tag));
	}

	[Fact]
	public async Task GivenACupsQueueReachedAsAPlainIppPrinterWhenItsCapabilitiesAreReadThenEveryBannerItPrintsIsListed()
	{
		// Arrange — CUPS-PDF's banners, typed, and its printer-type, which SharpIppNext reads only raw, as captured
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			JobSheetsSupported = new IppValue<JobSheets[]>([new JobSheets("none"), new JobSheets("classified"), new JobSheets("standard")])
		};

		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterOfficeSettingsTests.SecureUri, attributes);
		client.SetAttributeList(IppPrinterOfficeSettingsTests.SecureUri, IppPrinterOfficeSettingsTests.CupsOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([BannerPages.None, BannerPages.Start, BannerPages.End, BannerPages.Both], capabilities.BannerPages);
	}

	[Fact]
	public async Task GivenACupsQueueThatRefusesTheVendorOptionsRequestWhenItsCapabilitiesAreReadThenEveryBannerItsJobsTakeIsListed()
	{
		// Arrange — capabilities read the answer a job is checked against, not the vendor options' (ADR 0084 review)
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			JobSheetsSupported = new IppValue<JobSheets[]>([new JobSheets("none"), new JobSheets("classified"), new JobSheets("standard")])
		};

		FakeIppClient client = new FakeIppClient { JobTemplateFailureToThrow = new PrintException("Refused.") };
		client.AddPrinter(IppPrinterOfficeSettingsTests.SecureUri, attributes);
		client.SetAttributeList
		(
			IppPrinterOfficeSettingsTests.SecureUri,
			[.. IppPrinterOfficeSettingsTests.CupsOffice(), new IppAttribute(Tag.Integer, "print-darkness-supported", 30)]
		);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([BannerPages.None, BannerPages.Start, BannerPages.End, BannerPages.Both], capabilities.BannerPages);
		Assert.Equal(30, capabilities.DarknessLevels);
	}

	[Fact]
	public async Task GivenAPrinterWhoseOfficeSettingsCantBeAskedWhenItsCapabilitiesAreReadThenTheyComeFromItsAttributes()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			JobSheetsSupported = new IppValue<JobSheets[]>([new JobSheets("none"), new JobSheets("standard")])
		};

		FakeIppClient client = new FakeIppClient { AttributeListFailureToThrow = new PrintException("Not answered.") };
		client.AddPrinter(IppPrinterOfficeSettingsTests.SecureUri, attributes);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([BannerPages.None, BannerPages.Start], capabilities.BannerPages);
	}

	[Theory]
	[InlineData(typeof(FormatException))]
	[InlineData(typeof(OverflowException))]
	[InlineData(typeof(InvalidCastException))]
	public async Task GivenAPrinterWhoseOfficeSettingsCantBeReadWhenAJobWithOneIsSubmittedThenThrowsPrintException(Type unreadable)
	{
		// Arrange — the printer's answer to the raw request couldn't be read (provided by InlineData above)
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		client.AttributeListFailureToThrow = (Exception)Activator.CreateInstance(unreadable)!;
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { AccountId = "Sales" }, TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.IsType(unreadable, exception.InnerException);
	}

	[Fact]
	public async Task GivenAPrinterThatNamesItsBannersButIsntCupsWhenNoneIsAskedForThenOneKeywordIsSent()
	{
		// Arrange — ippeveprinter lists job-sheets-supported as a name, without printer-type
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient([new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "none")]);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { BannerPages = BannerPages.None }, TestContext.Current.CancellationToken);

		// Assert
		IppAttribute sheet = Assert.Single(client.LastVendorAttributes!.Job, attribute => attribute.Name == "job-sheets");
		Assert.Equal("none", sheet.Value);
		Assert.Equal(Tag.Keyword, sheet.Tag);
	}

	[Theory]
	[InlineData(ContentOptimization.Auto, "auto")]
	[InlineData(ContentOptimization.Text, "text")]
	[InlineData(ContentOptimization.Graphics, "graphic")]
	[InlineData(ContentOptimization.TextAndGraphics, "text-and-graphic")]
	[InlineData(ContentOptimization.Photo, "photo")]
	public async Task GivenAPrinterThatOptimisesWhenAskedThenItsKeywordIsSent(ContentOptimization optimization, string keyword)
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { OptimizeFor = optimization }, TestContext.Current.CancellationToken);

		// Assert
		IppAttribute sent = Assert.Single(client.LastVendorAttributes!.Job, attribute => attribute.Name == "print-content-optimize");
		Assert.Equal(Tag.Keyword, sent.Tag);
		Assert.Equal(keyword, sent.Value);
	}

	[Theory]
	[InlineData(ContentOptimization.Graphics, "graphics")]
	[InlineData(ContentOptimization.TextAndGraphics, "text-and-graphics")]
	public async Task GivenAPrinterOfThePluralSpellingWhenAskedThenItsSpellingIsSent(ContentOptimization optimization, string keyword)
	{
		// Arrange — as an HP Envy 5640 lists them, where PWG 5100.7 spells them graphic and text-and-graphic
		List<IppAttribute> office = [.. new[] { "auto", "photo", "graphics", "text", "text-and-graphics" }.Select(value => new IppAttribute(Tag.Keyword, "print-content-optimize-supported", value))];
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { OptimizeFor = optimization }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(keyword, Assert.Single(client.LastVendorAttributes!.Job, attribute => attribute.Name == "print-content-optimize").Value);
	}

	[Fact]
	public async Task GivenAPrinterThatDoesntOptimiseForPhotosWhenAskedThenNotSupportedBeforeAnythingIsSent()
	{
		// Arrange
		List<IppAttribute> office = IppPrinterOfficeSettingsTests.AbleOffice();
		office.RemoveAll(attribute => attribute is { Name: "print-content-optimize-supported" } && (string)attribute.Value == "photo");
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(office);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), new PrintOptions { OptimizeFor = ContentOptimization.Photo }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAnyAsync<NotSupportedException>(submit);
		Assert.Contains("Photo", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenNoneOfTheseSettingsWhenSubmittedThenThePrinterIsntAskedAndNothingIsAdded()
	{
		// Arrange
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(0, client.AttributeListRequestCount);
		Assert.True(client.LastVendorAttributes!.IsEmpty);
	}

	[Fact]
	public async Task GivenABatchOfJobsWithAPinWhenSubmittedThenThePrinterIsAskedOnceUntilFiveMinutesHavePassed()
	{
		// Arrange
		ManualTimeProvider clock = new ManualTimeProvider();
		FakeIppClient client = IppPrinterOfficeSettingsTests.CreateClient(IppPrinterOfficeSettingsTests.AbleOffice());
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client, adjust: context => context with { TimeProvider = clock });
		PrintOptions options = new PrintOptions { ReleasePin = IppPrinterOfficeSettingsTests.Pin, AccountId = "sales" };

		// Act
		for (int index = 0; index < 4; index++)
		{
			await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), options, TestContext.Current.CancellationToken);
		}

		int askedForTheBatch = client.AttributeListRequestCount;
		clock.Advance(TimeSpan.FromMinutes(5));
		await printer.SubmitAsync(IppPrinterOfficeSettingsTests.Document(), options, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(1, askedForTheBatch);
		Assert.Equal(2, client.AttributeListRequestCount);
	}

	[Fact]
	public async Task GivenAPrinterThatListsTheseSettingsWhenItsCapabilitiesAreReadThenTheyAreListed()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			JobPasswordSupported          = new IppValue<int>(8),
			JobAccountIdSupported         = new IppValue<bool>(true),
			JobAccountingUserIdSupported  = new IppValue<bool>(false),
			JobSheetsSupported            = new IppValue<JobSheets[]>([new JobSheets("none"), new JobSheets("job-start-sheet"), new JobSheets("job-both-sheets")]),
			PrintContentOptimizeSupported = new IppValue<PrintContentOptimize[]>([new PrintContentOptimize("auto"), new PrintContentOptimize("photo"), new PrintContentOptimize("text")])
		};

		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterOfficeSettingsTests.SecureUri, attributes);

		// The same, raw, as capabilities read them from the answer a job is checked against
		client.SetAttributeList
		(
			IppPrinterOfficeSettingsTests.SecureUri,
			[
				new IppAttribute(Tag.Integer, "job-password-supported", 8),
				new IppAttribute(Tag.Boolean, "job-account-id-supported", true),
				new IppAttribute(Tag.Boolean, "job-accounting-user-id-supported", false),
				new IppAttribute(Tag.Keyword, "job-sheets-supported", "none"),
				new IppAttribute(Tag.Keyword, "job-sheets-supported", "job-start-sheet"),
				new IppAttribute(Tag.Keyword, "job-sheets-supported", "job-both-sheets"),
				new IppAttribute(Tag.Keyword, "print-content-optimize-supported", "auto"),
				new IppAttribute(Tag.Keyword, "print-content-optimize-supported", "photo"),
				new IppAttribute(Tag.Keyword, "print-content-optimize-supported", "text")
			]
		);

		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(8, capabilities.MaxReleasePinLength);
		Assert.True(capabilities.SupportsAccountId);
		Assert.False(capabilities.SupportsAccountingUserId);
		Assert.Equal([BannerPages.None, BannerPages.Start, BannerPages.Both], capabilities.BannerPages);
		Assert.Equal([ContentOptimization.Auto, ContentOptimization.Text, ContentOptimization.Photo], capabilities.ContentOptimizations);
	}

	[Fact]
	public async Task GivenAPrinterThatListsNoneOfTheseWhenItsCapabilitiesAreReadThenNoneAreListed()
	{
		// Arrange — job-password-supported of 0 means no PIN
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes { JobPasswordSupported = new IppValue<int>(0) };
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterOfficeSettingsTests.SecureUri, attributes);
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(client);

		// Act
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(capabilities.MaxReleasePinLength);
		Assert.Null(capabilities.SupportsAccountId);
		Assert.Null(capabilities.SupportsAccountingUserId);
		Assert.Empty(capabilities.BannerPages);
		Assert.Empty(capabilities.ContentOptimizations);
	}

	[Fact]
	public void GivenAnIppPrinterWhenItsAppliedOptionsAreReadThenTheyIncludeTheseSettings()
	{
		// Arrange
		IppPrinter printer = IppPrinterOfficeSettingsTests.CreatePrinter(new FakeIppClient());

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		PrintOptionKinds office = PrintOptionKinds.ReleasePin | PrintOptionKinds.AccountId | PrintOptionKinds.AccountingUserId
								  | PrintOptionKinds.BannerPages | PrintOptionKinds.OptimizeFor;
		Assert.Equal(office, applied & office);
	}

	/// <summary>
	/// Creates what an office printer lists for these settings, as raw attributes: a PIN of up to 8 digits, accounts,
	/// IPP's banner keywords and every content optimisation.
	/// </summary>
	/// <returns>The attributes, to change in a test.</returns>
	private static List<IppAttribute> AbleOffice()
	{
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.Integer, "job-password-supported", 8),
			new IppAttribute(Tag.Keyword, "job-password-repertoire-configured", "iana_us-ascii_digits"),
			new IppAttribute(Tag.Boolean, "job-account-id-supported", true),
			new IppAttribute(Tag.Boolean, "job-accounting-user-id-supported", true),
		];

		attributes.AddRange(new[] { "none", "job-start-sheet", "job-end-sheet", "job-both-sheets" }.Select(value => new IppAttribute(Tag.Keyword, "job-sheets-supported", value)));
		attributes.AddRange(new[] { "auto", "graphic", "photo", "text", "text-and-graphic" }.Select(value => new IppAttribute(Tag.Keyword, "print-content-optimize-supported", value)));

		return attributes;
	}

	/// <summary>
	/// Lists a CUPS queue's banners and its printer-type, as the CUPS-PDF capture does.
	/// </summary>
	/// <returns>The raw attributes.</returns>
	private static List<IppAttribute> CupsOffice()
	{
		return
		[
			new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "none"),
			new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "classified"),
			new IppAttribute(Tag.NameWithoutLanguage, "job-sheets-supported", "standard"),
			new IppAttribute(Tag.Enum, "printer-type", 8581196),
		];
	}

	/// <summary>
	/// Creates a fake client on which the test printer lists the given raw attributes.
	/// </summary>
	/// <param name="office">The attributes.</param>
	/// <param name="printerUri">The printer's URI; the IPPS one if not given.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(IReadOnlyList<IppAttribute> office, Uri? printerUri = null)
	{
		Uri uri = printerUri ?? IppPrinterOfficeSettingsTests.SecureUri;
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(uri, new PrinterDescriptionAttributes());
		client.SetAttributeList(uri, office);

		return client;
	}

	/// <summary>
	/// Creates a small raw document.
	/// </summary>
	/// <returns>The content.</returns>
	private static PrintContent Document()
	{
		return PrintContent.FromRaw(new MemoryStream("Hello"u8.ToArray()));
	}

	/// <summary>
	/// Creates the printer under test, listing Validate-Job.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="printerUri">The printer's URI; the IPPS one if not given.</param>
	/// <param name="adjust">Changes the print context, if given.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client, Uri? printerUri = null, Func<IppPrintContext, IppPrintContext>? adjust = null)
	{
		IppPrintContext context = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard)
			.WithValidateJobs(true)
			.Build();

		return new IppPrinter
		(
			adjust is null ? context : adjust(context),
			printerUri ?? IppPrinterOfficeSettingsTests.SecureUri,
			new PrinterInfo { Id = "ipp:x", Name = "x" },
			["application/octet-stream", "application/pdf"],
			[IppOperation.PrintJob, IppOperation.ValidateJob]
		);
	}
}
