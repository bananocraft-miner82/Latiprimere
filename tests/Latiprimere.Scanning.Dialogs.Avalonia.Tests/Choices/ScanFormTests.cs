using Latiprimere.Scanning.Dialogs.Avalonia.Choices;
using Latiprimere.Scanning.Dialogs.Avalonia.Resources;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Choices;

/// <summary>
/// <see cref="ScanForm"/>: which settings each scanner gives, and the options they make.
/// </summary>
public sealed class ScanFormTests
{
	/// <summary>Gets an office scanner: a glass, and a feeder for both sides that has less.</summary>
	private static ScannerCapabilities Everything { get; } = new ScannerCapabilities
	{
		Flatbed      = OfficeScanner.Glass,
		Feeder       = OfficeScanner.SheetFeeder,
		FeederDuplex = OfficeScanner.SheetFeeder with { Resolutions = [75], ColorModes = [ScanColorMode.Grayscale] }
	};

	/// <summary>Gets the app's options on A4.</summary>
	private static ScanOptions OnA4 { get; } = new ScanOptions { MediaSize = MediaSize.A4 };

	[Fact]
	public void GivenAGlassOnlyWhenShownThenItOffersNoSourceAndNoTwoSides()
	{
		// Act
		ScanForm form = new ScanForm(new ScannerCapabilities { Flatbed = OfficeScanner.Glass }, ScanFormTests.OnA4 with { Duplex = true });

		// Assert
		Assert.True(form.CanScan);
		Assert.False(form.Source.IsOffered);
		Assert.False(form.IsDuplexOffered);
		Assert.Equal(["Colour", "Greyscale"], ScanFormTests.List(form.Color));
		Assert.Equal(["75 dpi", "300 dpi", "600 dpi"], ScanFormTests.List(form.Resolution));
		Assert.Equal("Everything on the glass", form.Paper.Choices[^1].Label);

		Assert.Equal
		(
			new ScanOptions { Source = ScanSource.Flatbed, ColorMode = ScanColorMode.Color, Resolution = 300, MediaSize = MediaSize.A4 },
			form.Build()
		);
	}

	[Fact]
	public void GivenAScannerWithOneOfEachWhenShownThenNothingButPaperIsOffered()
	{
		// Arrange
		ScanSourceCapabilities plain = OfficeScanner.Glass with { ColorModes = [ScanColorMode.Grayscale], Resolutions = [200] };

		// Act
		ScanForm form = new ScanForm(new ScannerCapabilities { Flatbed = plain }, ScanFormTests.OnA4);

		// Assert
		Assert.Equal((false, false, true), (form.Color.IsOffered, form.Resolution.IsOffered, form.Paper.IsOffered));
		Assert.Equal((ScanColorMode.Grayscale, 200), (form.Build().ColorMode, form.Build().Resolution));
	}

	[Fact]
	public void GivenGlassAndFeederWhenEitherMayBeUsedThenOnlyWhatBothHaveIsOffered()
	{
		// Act
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4);

		// Assert
		Assert.Equal(["Feeder, else the glass", "Glass", "Feeder"], ScanFormTests.List(form.Source));
		Assert.Equal(ScanSource.Automatic, form.Build().Source);
		Assert.Equal(["75 dpi", "300 dpi"], ScanFormTests.List(form.Resolution));

		// Legal only goes through the feeder, and A6 only on the glass
		Assert.DoesNotContain(form.Paper.Choices, choice => MediaSize.Legal.Equals(choice.Value) || MediaSize.A6.Equals(choice.Value));
		Assert.Contains(form.Paper.Choices, choice => MediaSize.Letter.Equals(choice.Value));
		Assert.Equal("Everything the scanner sees", form.Paper.Choices[^1].Label);
	}

	[Fact]
	public void GivenAChoiceOnlyTheGlassHasWhenTheFeederIsChosenThenItComesBackWithTheGlass()
	{
		// Arrange
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4 with { Source = ScanSource.Flatbed });
		ScanFormTests.Choose(form.Resolution, 600);

		// Act
		ScanFormTests.Choose(form.Source, ScanSource.Feeder);
		int? fed = form.Build().Resolution;
		string all = form.Paper.Choices[^1].Label;
		ScanFormTests.Choose(form.Source, ScanSource.Flatbed);

		// Assert
		Assert.Equal((300, 600), (fed, form.Build().Resolution));
		Assert.Equal("As long as the feeder takes", all);
	}

	[Fact]
	public void GivenBothSidesWhenChosenThenTheSettingsAreTheFeedersForThat()
	{
		// Arrange
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4);
		List<string?> changed = [];
		form.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

		// Act
		form.IsDuplex = true;
		ScanOptions both = form.Build();
		bool takesLegal = form.Paper.Choices.Any(choice => MediaSize.Legal.Equals(choice.Value));
		ScanFormTests.Choose(form.Source, ScanSource.Flatbed);
		ScanOptions glass = form.Build();

		// Assert
		Assert.Equal((true, ScanSource.Automatic, ScanColorMode.Grayscale, 75), (both.Duplex, both.Source, both.ColorMode, both.Resolution));
		Assert.Equal((false, ScanColorMode.Color, 300), (glass.Duplex, glass.ColorMode, glass.Resolution));
		Assert.True(takesLegal);
		Assert.False(form.IsDuplexOffered);
		Assert.Contains(nameof(form.IsDuplexOffered), changed);
	}

	[Theory]
	[InlineData(ScanSource.Automatic)]
	[InlineData(ScanSource.Feeder)]
	public void GivenAOneSidedFeederWhenBothSidesAreChosenThenEachPassIsOneSideFromTheFeeder(ScanSource source)
	{
		// Arrange
		ScannerCapabilities oneSided = ScanFormTests.Everything with { FeederDuplex = null };
		ScanForm form = new ScanForm(oneSided, ScanFormTests.OnA4 with { Source = source, Resolution = 600 });
		bool isOffered = form.IsDuplexOffered;
		bool before = form.NeedsTwoPasses;

		// Act
		form.IsDuplex = true;

		// Assert — the feeder has no 600 dpi, which the glass has
		Assert.Equal((true, false, true), (isOffered, before, form.NeedsTwoPasses));
		Assert.Equal((ScanSource.Feeder, false, 300), (form.Build().Source, form.Build().Duplex, form.Build().Resolution));
		Assert.Equal((source, true), (form.Wanted.Source, form.Wanted.Duplex));
	}

	[Fact]
	public void GivenAFeederThatDoesBothSidesWhenTheyAreChosenThenOnePassWillDo()
	{
		// Act
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4 with { Duplex = true });

		// Assert
		Assert.Equal((false, true), (form.NeedsTwoPasses, form.Build().Duplex));
	}

	[Fact]
	public void GivenAFeederThatDoesBothSidesOnlyAsPdfWhenTheyAreChosenThenItTakesTwoPasses()
	{
		// Arrange
		ScannerCapabilities pdfOnly = ScanFormTests.Everything with { FeederDuplex = OfficeScanner.SheetFeeder with { Formats = [ScanFormat.Pdf] } };

		// Act
		ScanForm form = new ScanForm(pdfOnly, ScanFormTests.OnA4 with { Duplex = true });

		// Assert
		Assert.True(form.NeedsTwoPasses);
	}

	[Fact]
	public void GivenNoPaperSizeWhenShownThenEverythingIsChosen()
	{
		// Act
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanOptions.Default);

		// Assert
		Assert.Equal("Everything the scanner sees", form.Paper.Selected?.Label);
		Assert.Null(form.Build().MediaSize);
	}

	[Fact]
	public void GivenAPaperSizeThatDoesNotFitWhenShownThenTheUsualOneIsChosen()
	{
		// Act
		ScanForm form = new ScanForm(new ScannerCapabilities { Flatbed = OfficeScanner.Glass }, new ScanOptions { MediaSize = MediaSize.A3 });

		// Assert
		Assert.Equal(UsualPaper.GetForThisComputer(), form.Build().MediaSize);
		Assert.Equal(MediaSize.A3, form.Wanted.MediaSize);
	}

	[Fact]
	public void GivenTheAppsOwnPaperSizeWhenShownThenItIsAChoice()
	{
		// Arrange
		MediaSize card = MediaSize.Custom(85, 54);

		// Act
		ScanForm form = new ScanForm(new ScannerCapabilities { Flatbed = OfficeScanner.Glass }, new ScanOptions { MediaSize = card });

		// Assert
		Assert.Equal(card, form.Build().MediaSize);
	}

	[Theory]
	[InlineData(450, 600)]
	[InlineData(200, 300)]
	[InlineData(1, 75)]
	[InlineData(9600, 600)]
	public void GivenAResolutionTheScannerHasNotWhenShownThenTheNearestIsChosen(int wanted, int expected)
	{
		// Act
		ScanForm form = new ScanForm(new ScannerCapabilities { Flatbed = OfficeScanner.Glass }, ScanFormTests.OnA4 with { Resolution = wanted });

		// Assert
		Assert.Equal(expected, form.Build().Resolution);
	}

	[Fact]
	public void GivenAScannerThatSaysNothingWhenShownThenTheAppsOptionsAreKept()
	{
		// Arrange
		ScanSourceCapabilities silent = new ScanSourceCapabilities { MaximumWidthMillimeters = 216, MaximumHeightMillimeters = 297 };
		ScanOptions options = new ScanOptions { ColorMode = ScanColorMode.Grayscale, Resolution = 150, MediaSize = MediaSize.A5, MaxDocumentBytes = 9 };

		// Act
		ScanForm form = new ScanForm(new ScannerCapabilities { Flatbed = silent }, options);

		// Assert
		Assert.Equal((false, false), (form.Color.IsOffered, form.Resolution.IsOffered));
		Assert.Equal(options with { Source = ScanSource.Flatbed }, form.Build());
	}

	[Fact]
	public void GivenGlassAndFeederWithNothingInCommonWhenEitherMayBeUsedThenTheScannerIsLeftToChoose()
	{
		// Arrange
		ScannerCapabilities apart = new ScannerCapabilities
		{
			Flatbed = OfficeScanner.Glass with { Resolutions = [600], ColorModes = [ScanColorMode.Color] },
			Feeder  = OfficeScanner.SheetFeeder with { Resolutions = [200], ColorModes = [ScanColorMode.Grayscale] }
		};

		// Act
		ScanOptions built = new ScanForm(apart, ScanFormTests.OnA4 with { Resolution = 600, ColorMode = ScanColorMode.Color }).Build();

		// Assert
		Assert.Equal((null, ScanColorMode.Automatic), (built.Resolution, built.ColorMode));
	}

	[Fact]
	public void GivenAFeederThatOnlyMakesPdfsWhenShownThenOnlyTheGlassIsThere()
	{
		// Arrange
		ScanSourceCapabilities pdfOnly = OfficeScanner.SheetFeeder with { Formats = [ScanFormat.Pdf] };

		// Act
		ScanForm form = new ScanForm
		(
			new ScannerCapabilities { Flatbed = OfficeScanner.Glass, Feeder = pdfOnly, FeederDuplex = OfficeScanner.SheetFeeder },
			ScanFormTests.OnA4
		);

		ScanForm none = new ScanForm(new ScannerCapabilities { Feeder = pdfOnly }, ScanFormTests.OnA4);

		// Assert
		Assert.Equal((true, false, false), (form.CanScan, form.Source.IsOffered, form.IsDuplexOffered));
		Assert.False(none.CanScan);
	}

	[Fact]
	public void GivenAnAppThatWantsPdfWhenBuiltThenItIsAsJpeg()
	{
		// Act
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4 with { Format = ScanFormat.Pdf });

		// Assert
		Assert.Equal(ScanFormat.Jpeg, form.Build().Format);
	}

	[Fact]
	public void GivenAListThatLetsGoOfItsChoiceWhenItsChoicesAreReplacedThenItIsKept()
	{
		// Arrange
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4 with { Source = ScanSource.Flatbed });

		// Act
		form.Resolution.Selected = null;
		form.Resolution.Selected = new Choice("9 dpi", 9);

		// Assert
		Assert.Equal(300, form.Build().Resolution);
	}

	[Fact]
	public void GivenASettingWhenAnotherChangesThenItsListStaysTheSame()
	{
		// Arrange
		ScanForm form = new ScanForm(ScanFormTests.Everything, ScanFormTests.OnA4);
		IReadOnlyList<Choice> before = form.Paper.Choices;

		// Act
		ScanFormTests.Choose(form.Color, ScanColorMode.Grayscale);

		// Assert
		Assert.Same(before, form.Paper.Choices);
		Assert.Equal(ScanDialogStrings.ColorGrayscale, form.Color.Selected?.Label);
	}

	/// <summary>Lists a setting's choices.</summary>
	private static string[] List(ScanSetting setting)
	{
		return [.. setting.Choices.Select(choice => choice.Label)];
	}

	/// <summary>Chooses a value, as the user does.</summary>
	private static void Choose(ScanSetting setting, object value)
	{
		setting.Selected = setting.Choices.Single(choice => value.Equals(choice.Value));
	}
}
