using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class OptionsViewModelTests
{
	private const PrintOptionKinds Everything = (PrintOptionKinds)0x3FFFFFFF;

	private static readonly InputTray Manual = new InputTray { Id = "manual", Name = "Manual" };

	[Fact]
	public void GivenNothingChangedWhenBuiltThenEverySettingIsThePrintersDefault()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		// Act
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert: only the job's name, from the document, is set
		Assert.Equal("Invoice.pdf", built.JobName);
		Assert.Equal(1, built.Copies);
		Assert.Null(built.Collate);
		Assert.Empty(built.PageRanges);
		Assert.Null(built.MediaSize);
		Assert.Null(built.InputTray);
		Assert.Equal(DuplexMode.PrinterDefault, built.Duplex);
		Assert.Equal(PageOrientation.PrinterDefault, built.Orientation);
		Assert.Equal(ColorMode.PrinterDefault, built.ColorMode);
		Assert.Equal(PrintQuality.PrinterDefault, built.Quality);
		Assert.Null(built.Resolution);
		Assert.Equal(1, built.PagesPerSheet);
		Assert.Equal(ScalingMode.PrinterDefault, built.Scaling);
		Assert.Empty(built.Finishings);
		Assert.False(built.Borderless);
		Assert.False(built.Hold);
		Assert.Null(built.Priority);
		Assert.Null(built.AccountId);
		Assert.Null(built.AccountingUserId);
		Assert.Null(built.ReleasePin);
		Assert.Equal(BannerPages.PrinterDefault, built.BannerPages);
		Assert.Equal(ContentOptimization.PrinterDefault, built.OptimizeFor);
		Assert.False(built.Booklet);
		Assert.Null(built.Darkness);
		Assert.Null(built.PrintSpeed);
		Assert.Equal(MediaTracking.PrinterDefault, built.MediaTracking);
		Assert.Empty(built.VendorOptions);
		Assert.Null(built.OutputFile);
	}

	[Fact]
	public void GivenControlsChangedWhenBuiltThenEachSetsItsSetting()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		options.JobName = "Monthly report";
		options.Copies = 2;
		options.Collate.Selected = options.Collate.Choices[1];
		options.PageRangesText = "1-3, 7";
		OptionsViewModelTests.Choose(options.PaperSize, MediaSize.A4);
		OptionsViewModelTests.Choose(options.InputTray, OptionsViewModelTests.Manual);
		OptionsViewModelTests.Choose(options.Duplex, DuplexMode.LongEdge);
		OptionsViewModelTests.Choose(options.ColorMode, ColorMode.Monochrome);
		OptionsViewModelTests.Choose(options.Quality, PrintQuality.High);
		OptionsViewModelTests.Choose(options.Resolution, PrintResolution.Symmetric(600));
		OptionsViewModelTests.Choose(options.PagesPerSheet, 4);
		options.Finishings.Single(finishing => (Finishing)finishing.Value == Finishing.Staple).IsChecked = true;

		// Act
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.Equal("Monthly report", built.JobName);
		Assert.Equal(2, built.Copies);
		Assert.True(built.Collate);
		Assert.Equal([new PageRange(1, 3), new PageRange(7, 7)], built.PageRanges);
		Assert.Equal(MediaSize.A4, built.MediaSize);
		Assert.Equal(OptionsViewModelTests.Manual, built.InputTray);
		Assert.Equal(DuplexMode.LongEdge, built.Duplex);
		Assert.Equal(ColorMode.Monochrome, built.ColorMode);
		Assert.Equal(PrintQuality.High, built.Quality);
		Assert.Equal(PrintResolution.Symmetric(600), built.Resolution);
		Assert.Equal(4, built.PagesPerSheet);
		Assert.Equal([Finishing.Staple], built.Finishings);
	}

	[Theory]
	[InlineData(4, new[] { 2, 3, 4 })]
	[InlineData(null, new[] { 2, 3 })]
	public void GivenWhatThePrinterAndLatiprimerePlaceWhenPagesPerSheetOfferedThenTheirCountsAboveOneAreListed(int? maximum, int[] expected)
	{
		// Arrange — the printer places 2 and 3; Latiprimere places any count to the maximum (provided by InlineData above)
		PrinterCapabilities capabilities = new PrinterCapabilities { PagesPerSheet = [1, 3, 2], MaxPagesPerSheet = maximum };

		// Act
		IEnumerable<int> counts = OptionsViewModel.PagesPerSheetCounts(capabilities);

		// Assert
		Assert.Equal(expected, counts);
	}

	[Fact]
	public void GivenSettingsThePrintSystemDoesNotApplyWhenChangedThenTheyAreLeftAtTheDefault()
	{
		// Arrange — a Windows queue applies neither finishings nor duplex in this case
		PrintOptionKinds applied = OptionsViewModelTests.Everything & ~(PrintOptionKinds.Finishings | PrintOptionKinds.Duplex);
		OptionsViewModel options = new OptionsViewModel(OptionsViewModelTests.FullCapabilities(), applied, new FakeViewServices());

		OptionsViewModelTests.Choose(options.Duplex, DuplexMode.LongEdge);
		options.Finishings[0].IsChecked = true;

		// Act
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.False(options.Duplex.IsApplied);
		Assert.NotNull(options.Duplex.NotAppliedText);
		Assert.False(options.FinishingsApplied);
		Assert.Equal(DuplexMode.PrinterDefault, built.Duplex);
		Assert.Empty(built.Finishings);
	}

	[Fact]
	public void GivenAListThePrinterDoesNotReportWhenShownThenOffersEveryValueMarkedAsNotListed()
	{
		// Arrange
		PrinterCapabilities nothing = new PrinterCapabilities();

		// Act
		OptionsViewModel options = OptionsViewModelTests.Create(nothing);

		// Assert: printer default, then one-sided, long edge and short edge, each marked
		Assert.Equal(4, options.Duplex.Choices.Count);
		Assert.All(options.Duplex.Choices.Skip(1), choice => Assert.Contains("not listed", choice.Label, StringComparison.Ordinal));
		Assert.Contains(options.PaperSize.Choices, choice => MediaSize.Letter.Equals(choice.Value));
	}

	[Fact]
	public void GivenAListThePrinterReportsWhenShownThenOffersOnlyThose()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities { DuplexModes = [DuplexMode.OneSided, DuplexMode.LongEdge] };

		// Act
		OptionsViewModel options = OptionsViewModelTests.Create(capabilities);

		// Assert
		Assert.Equal(["Printer default", "One-sided", "Two-sided, long edge"], options.Duplex.Choices.Select(choice => choice.Label));
	}

	[Theory]
	[InlineData("", "")]
	[InlineData("3", "3-3")]
	[InlineData("1-3, 7", "1-3 7-7")]
	[InlineData(" 2 - 4 ,9- ", "2-4 9-2147483647")]
	public void GivenPagesTypedWhenParsedThenGivesTheRanges(string text, string expected)
	{
		// Arrange — text is pages as people type them; expected is each range as first-last

		// Act
		(IReadOnlyList<PageRange> ranges, string? error) = OptionsViewModel.ParsePageRanges(text);

		// Assert
		Assert.Null(error);
		Assert.Equal(expected, string.Join(' ', ranges.Select(range => $"{range.First}-{range.Last}")));
	}

	[Theory]
	[InlineData("0")]
	[InlineData("3-1")]
	[InlineData("two")]
	[InlineData("1-2-3")]
	[InlineData("4, 2")]
	[InlineData("1-5, 3")]
	public void GivenPagesThatAreWrongWhenParsedThenSaysWhy(string text)
	{
		// Arrange — text is a page 0, a range backwards, not a number, two dashes, or ranges out of order or overlapping

		// Act
		(IReadOnlyList<PageRange> ranges, string? error) = OptionsViewModel.ParsePageRanges(text);

		// Assert
		Assert.Empty(ranges);
		Assert.NotNull(error);
	}

	[Fact]
	public void GivenPagesThatAreWrongWhenBuiltThenGivesNoOptionsButWhy()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		options.PageRangesText = "5-2";

		// Act
		OptionsBuildResult result = options.Build("Invoice.pdf");

		// Assert
		Assert.Null(result.Options);
		Assert.Equal(options.PageRangesError, result.Error);
	}

	[Fact]
	public void GivenRawDataWhenBuiltThenPagesAreLeftOut()
	{
		// Arrange — raw data's pages can't be seen, so Latiprimere refuses page ranges for it
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		options.PageRangesText = "1-2";
		options.IsRaw = true;

		// Act
		PrintOptions built = options.Build("label.zpl").Options!;

		// Assert
		Assert.False(options.PageRangesEnabled);
		Assert.Empty(built.PageRanges);
	}

	[Fact]
	public void GivenAnImageWhenAScalingIsChosenThenItIsSetAndOtherwiseNot()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		OptionsViewModelTests.Choose(options.Scaling, ScalingMode.Fill);

		// Act
		PrintOptions forPdf = options.Build("Invoice.pdf").Options!;

		options.IsImage = true;

		PrintOptions forImage = options.Build("Photo.jpg").Options!;

		// Assert
		Assert.Equal(ScalingMode.PrinterDefault, forPdf.Scaling);
		Assert.Equal(ScalingMode.Fill, forImage.Scaling);
	}

	[Fact]
	public void GivenACustomSizeInsideARangeWhenBuiltThenItIsTheSizeWithoutWarning()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		options.PaperSize.Selected = options.PaperSize.Choices.Single(choice => ReferenceEquals(choice.Value, OptionsViewModel.CustomSize));
		options.CustomWidth = 100;
		options.CustomHeight = 150;

		// Act
		PrintOptions built = options.Build("label.pdf").Options!;

		// Assert
		Assert.True(options.IsCustomSize);
		Assert.Null(options.CustomSizeWarning);
		Assert.Equal(100, built.MediaSize!.WidthMillimeters, 1);
		Assert.Equal(150, built.MediaSize.HeightMillimeters, 1);
	}

	[Fact]
	public void GivenACustomSizeOutsideEveryRangeWhenTypedThenWarns()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		options.PaperSize.Selected = options.PaperSize.Choices.Single(choice => ReferenceEquals(choice.Value, OptionsViewModel.CustomSize));

		// Act
		options.CustomWidth = 1000;

		// Assert
		Assert.NotNull(options.CustomSizeWarning);
	}

	[Theory]
	[InlineData(true, true)]
	[InlineData(false, false)]
	public void GivenAPrintableAreaWhenShownThenBorderlessIsOfferedOnlyWhereItAllowsIt(bool canPrintBorderless, bool offered)
	{
		// Arrange — canPrintBorderless is what the paper's printable area says
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		options.Borderless = true;

		// Act
		options.Area = new PrintableArea { Size = MediaSize.A4, Margins = PageMargins.None, CanPrintBorderless = canPrintBorderless };

		// Assert
		Assert.Equal(offered, options.BorderlessAllowed);
		Assert.Equal(offered, options.Build("Photo.jpg").Options!.Borderless);
	}

	[Fact]
	public void GivenHoldAndAPriorityChosenWhenBuiltThenTheJobIsSentHeldWithThatPriority()
	{
		// Arrange (ADR 0077)
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		// Act
		options.Hold = true;
		options.Priority = 75;
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.True(options.HoldAllowed);
		Assert.True(options.PriorityAllowed);
		Assert.True(built.Hold);
		Assert.Equal(75, built.Priority);
	}

	[Fact]
	public void GivenOfficeAndLabelSettingsChosenWhenBuiltThenEachIsSent()
	{
		// Arrange (ADR 0084)
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		// Act
		options.AccountId = "sales";
		options.AccountingUserId = "ann";
		options.ReleasePin = "4711";
		OptionsViewModelTests.Choose(options.BannerPages, BannerPages.Start);
		OptionsViewModelTests.Choose(options.OptimizeFor, ContentOptimization.Text);
		options.Booklet = true;
		options.Darkness = -20;
		options.PrintSpeed = 101.6m;
		OptionsViewModelTests.Choose(options.MediaTracking, MediaTracking.Gap);
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.Equal("sales", built.AccountId);
		Assert.Equal("ann", built.AccountingUserId);
		Assert.Equal("4711", built.ReleasePin);
		Assert.Equal(BannerPages.Start, built.BannerPages);
		Assert.Equal(ContentOptimization.Text, built.OptimizeFor);
		Assert.True(built.Booklet);
		Assert.Equal(-20, built.Darkness);
		Assert.Equal(101.6, built.PrintSpeed);
		Assert.Equal(MediaTracking.Gap, built.MediaTracking);
		Assert.Equal("25.4 to 304.8 mm/s".Replace(".", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal), options.PrintSpeedsText);
	}

	[Fact]
	public void GivenAPrinterThatSaysItCantTakeAnAccountOrBookletsWhenBuiltThenNeitherIsSent()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities() with { SupportsAccountId = false, SupportsBooklet = false, MaxReleasePinLength = 0 });

		// Act
		options.AccountId = "sales";
		options.Booklet = true;
		options.ReleasePin = "4711";
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.False(options.AccountIdAllowed);
		Assert.False(options.BookletAllowed);
		Assert.False(options.ReleasePinAllowed);
		Assert.Null(built.AccountId);
		Assert.False(built.Booklet);
		Assert.Null(built.ReleasePin);
	}

	[Fact]
	public void GivenAPinTooLongForPrintOptionsWhenBuiltThenSaysWhyWithoutShowingIt()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		// Act
		options.ReleasePin = new string('7', 300);
		OptionsBuildResult result = options.Build("Invoice.pdf");

		// Assert
		Assert.Null(result.Options);
		Assert.NotNull(result.Error);
		Assert.DoesNotContain("7777", result.Error, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFractionTypedWhenBuiltThenTheWholeNumberTheBoxShowsIsSent()
	{
		// Arrange: the boxes show "0", which rounds halves away from zero; a cast would cut 50.7 to 50
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());

		// Act
		options.Priority = 50.7m;
		options.Copies = 2.5m;
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.Equal(51, built.Priority);
		Assert.Equal(3, built.Copies);
	}

	[Fact]
	public void GivenAPrinterThatSaysItCantHoldOrOrderJobsWhenBuiltThenNeitherIsSent()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities() with { SupportsHoldingJobs = false, SupportsJobPriority = false });

		// Act
		options.Hold = true;
		options.Priority = 75;
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.False(options.HoldAllowed);
		Assert.False(options.PriorityAllowed);
		Assert.False(built.Hold);
		Assert.Null(built.Priority);
	}

	[Fact]
	public async Task GivenAnOutputFileChosenWhenBuiltThenTheJobPrintsToIt()
	{
		// Arrange
		FakeViewServices dialogs = new FakeViewServices { OutputFile = "C:\\Out\\Printed.pdf" };
		OptionsViewModel options = new OptionsViewModel(OptionsViewModelTests.FullCapabilities(), OptionsViewModelTests.Everything, dialogs);

		// Act
		await options.PickOutputFileCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("C:\\Out\\Printed.pdf", options.Build("Invoice.pdf").Options!.OutputFile);
	}

	[Fact]
	public void GivenAVendorOptionChangedWhenBuiltThenItIsSetByItsKey()
	{
		// Arrange
		OptionsViewModel options = OptionsViewModelTests.Create(OptionsViewModelTests.FullCapabilities());
		VendorOptionEditorViewModel editor = Assert.Single(options.VendorOptions);

		editor.SelectedChoice = editor.Choices[2];

		// Act
		PrintOptions built = options.Build("Invoice.pdf").Options!;

		// Assert
		Assert.Equal("4", built.VendorOptions["ipp:number-up"]);
	}

	private static OptionsViewModel Create(PrinterCapabilities capabilities)
	{
		return new OptionsViewModel(capabilities, OptionsViewModelTests.Everything, new FakeViewServices());
	}

	private static void Choose(ChoiceOptionViewModel option, object value)
	{
		option.Selected = option.Choices.Single(choice => value.Equals(choice.Value));
	}

	private static PrinterCapabilities FullCapabilities()
	{
		return new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A4, MediaSize.Letter],
			DefaultMediaSize = MediaSize.A4,
			CustomMediaSizes = [new MediaSizeRange { MinWidthMillimeters = 50, MaxWidthMillimeters = 216, MinHeightMillimeters = 50, MaxHeightMillimeters = 356 }],
			InputTrays = [OptionsViewModelTests.Manual],
			DuplexModes = [DuplexMode.OneSided, DuplexMode.LongEdge, DuplexMode.ShortEdge],
			ColorModes = [ColorMode.Monochrome, ColorMode.Color],
			PrintQualities = [PrintQuality.Draft, PrintQuality.Normal, PrintQuality.High],
			Resolutions = [PrintResolution.Symmetric(300), PrintResolution.Symmetric(600)],
			PagesPerSheet = [2, 3],
			MaxPagesPerSheet = 4,
			Finishings = [Finishing.Staple, Finishing.Punch],
			MaxCopies = 99,
			BannerPages = [BannerPages.None, BannerPages.Start],
			ContentOptimizations = [ContentOptimization.Auto, ContentOptimization.Text],
			MediaTrackings = [MediaTracking.Continuous, MediaTracking.Gap],
			PrintSpeeds = [new PrintSpeedRange { MinMillimetersPerSecond = 25.4, MaxMillimetersPerSecond = 304.8 }],
			DarknessLevels = 30,
			VendorOptions =
			[
				new VendorOption
				{
					Key = "ipp:number-up",
					DisplayName = "Pages per sheet",
					Choices = [new VendorOptionChoice { Value = "2", DisplayName = "2" }, new VendorOptionChoice { Value = "4", DisplayName = "4" }],
				},
			],
		};
	}
}
