using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class FormBuilderTests
{
	[Fact]
	public void GivenAKnownDefaultWhenListedThenTheFirstChoiceSaysWhatItIs()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder().WithCapabilities(PrintFormSetupBuilder.EverythingPrinter);

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.Equal(DialogStrings.FormatPrinterDefaultNamed("A4"), form.Main.Paper.Choices[0].Label);
		Assert.Equal(DialogStrings.FormatPrinterDefaultNamed(DialogStrings.SidesOne), form.Main.Sides.Choices[0].Label);
		Assert.Equal(DialogStrings.FormatPrinterDefaultNamed(DialogStrings.FormatResolutionDpi(600)), form.More.Resolution.Choices[0].Label);
		Assert.Equal(DialogStrings.PrinterDefault, form.More.Tray.Choices[0].Label);
		Assert.Equal("1", form.More.PagesPerSheet.Choices[0].Label);
	}

	[Theory]
	[InlineData(null, false)]
	[InlineData(DuplexMode.OneSided, false)]
	[InlineData(DuplexMode.LongEdge, true)]
	public void GivenOneValueWhenItIsTheDefaultThenThereIsNothingToChoose(DuplexMode? standard, bool expected)
	{
		// Arrange — a printer that lists one-sided only, its default, and whether there is anything to choose
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { DuplexModes = [DuplexMode.OneSided], DefaultDuplexMode = standard });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.Equal(expected, form.Main.Sides.IsOffered);
	}

	[Fact]
	public void GivenOneValueWhenTheAppSetsItThenItIsUsedThoughNotShown()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { ColorModes = [ColorMode.Monochrome] })
			.WithStart(new PrintOptions { ColorMode = ColorMode.Monochrome })
			.BuildForm();

		// Act
		PrintFormResult result = form.Build();

		// Assert
		Assert.False(form.Main.Color.IsOffered);
		Assert.Null(form.Notice);
		Assert.Equal(ColorMode.Monochrome, result.Options!.ColorMode);
	}

	[Fact]
	public void GivenAValueThePrinterDoesNotListWhenMadeThenItGoesBackToTheDefault()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithStart(new PrintOptions
			{
				InputTray = new InputTray { Id = "tray-9", Name = "Tray 9" },
				Finishings = [Finishing.Staple, Finishing.Fold],
				PrintSpeed = 300,
				Copies = 100,
				MediaSize = MediaSize.A3
			})
			.BuildForm();

		// Act
		PrintOptions options = form.Build().Options!;

		// Assert
		Assert.Equal
		(
			PrintOptionKinds.InputTray | PrintOptionKinds.Finishings | PrintOptionKinds.PrintSpeed | PrintOptionKinds.Copies
				| PrintOptionKinds.MediaSize,
			form.Unavailable
		);

		Assert.Null(options.InputTray);
		Assert.Equal([Finishing.Staple], options.Finishings);
		Assert.Null(options.PrintSpeed);
		Assert.Equal(1, options.Copies);
		Assert.Null(options.MediaSize);
	}

	[Fact]
	public void GivenAValueWhenThePrinterDoesNotSayThenItIsOfferedSoItCanBeTakenOff()
	{
		// Arrange — a printer that says nothing about itself
		PrintForm form = new PrintFormSetupBuilder()
			.WithStart(new PrintOptions
			{
				Duplex = DuplexMode.LongEdge,
				Orientation = PageOrientation.ReverseLandscape,
				Finishings = [Finishing.Fold],
				ReleasePin = "1234",
				Booklet = false,
				Hold = true
			})
			.BuildForm();

		// Act
		PrintOptions before = form.Build().Options!;
		form.Main.Sides.Selected = form.Main.Sides.Choices[0];
		form.Office.Pin.Text = string.Empty;
		PrintOptions after = form.Build().Options!;

		// Assert
		Assert.Null(form.Notice);
		Assert.True(form.Main.Sides.IsOffered);
		Assert.True(form.More.Finishings.IsOffered);
		Assert.True(form.Office.Pin.IsOffered);
		Assert.True(form.Office.Hold.IsOffered);
		Assert.Equal(DuplexMode.LongEdge, before.Duplex);
		Assert.Equal(PageOrientation.ReverseLandscape, before.Orientation);
		Assert.Equal([Finishing.Fold], before.Finishings);
		Assert.Equal("1234", before.ReleasePin);
		Assert.Equal(DuplexMode.PrinterDefault, after.Duplex);
		Assert.Null(after.ReleasePin);
	}

	[Fact]
	public void GivenATrayWithAnotherNameWhenTheIdIsTheSameThenItIsFound()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithStart(new PrintOptions { InputTray = new InputTray { Id = "tray-2", Name = "Saved last year" } });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.Equal("Tray 2", form.More.Tray.Selected!.Label);
		Assert.Equal(3, form.More.Tray.Choices.Count);
	}

	[Theory]
	[InlineData(null, "2,4")]
	[InlineData(100, "2,3,4,6,9,16")]
	[InlineData(6, "2,3,4,6")]
	public void GivenPagesPerSheetWhenListedThenThoseThePrinterOrLatiprimerePlacesAreOffered(int? most, string expected)
	{
		// Arrange — the most Latiprimere places, and the counts offered when the app starts from 3
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { PagesPerSheet = [1, 2, 4], MaxPagesPerSheet = most })
			.WithStart(new PrintOptions { PagesPerSheet = 3 });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.Equal(expected, string.Join(",", form.More.PagesPerSheet.Choices.Skip(1).Select(choice => choice.Value)));
		Assert.Equal(most is null, form.Unavailable == PrintOptionKinds.PagesPerSheet);
	}

	[Theory]
	[InlineData(PrintOptionKinds.PagesPerSheet)]
	[InlineData(PrintOptionKinds.Duplex)]
	[InlineData(PrintOptionKinds.Collate)]
	public void GivenAFixedValueABookletExcludesWhenMadeThenNoBookletIsOffered(PrintOptionKinds kept)
	{
		// Arrange — a setting the app keeps to itself, with a value no booklet can have
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithOffered(OptionGroups.All & ~kept)
			.WithStart(new PrintOptions { PagesPerSheet = 2, Duplex = DuplexMode.LongEdge, Collate = false });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.False(form.More.Booklet.IsOffered);
	}

	[Fact]
	public void GivenAFixedBookletWhenBuiltThenWhatItExcludesCannotBeChosen()
	{
		// Arrange
		PrintForm form = new PrintFormSetupBuilder()
			.WithCapabilities(PrintFormSetupBuilder.EverythingPrinter)
			.WithOffered(OptionGroups.All & ~PrintOptionKinds.Booklet)
			.WithStart(new PrintOptions { Booklet = true, Copies = 2 })
			.BuildForm();

		// Act
		form.Main.Sides.Selected = form.Main.Sides.Choices[1];
		PrintOptions options = form.Build().Options!;

		// Assert
		Assert.False(form.Main.Sides.IsEnabled);
		Assert.True(options.Booklet);
		Assert.Equal(DuplexMode.PrinterDefault, options.Duplex);
	}

	[Fact]
	public void GivenAPrinterThatPrintsOneCopyWhenMadeThenCopiesAreLeftOut()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder().WithCapabilities(new PrinterCapabilities { MaxCopies = 1 });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.False(form.Main.Copies.IsOffered);
		Assert.Equal(1, form.Build().Options!.Copies);
	}
}
