using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Choices.Builders;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Choices;

public sealed class PaperChoicesTests
{
	/// <summary>A label printer's roll, up to 104 mm wide.</summary>
	private static readonly MediaSizeRange Roll = new MediaSizeRange
	{
		MinWidthMillimeters = 20,
		MaxWidthMillimeters = 104,
		MinHeightMillimeters = 10,
		MaxHeightMillimeters = 990,
		IsRoll = true
	};

	[Fact]
	public void GivenAPrinterThatListsNoPaperWhenMadeThenTheCommonSizesAreOffered()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder();

		// Act
		PaperOption paper = setup.BuildForm().Main.Paper;

		// Assert
		Assert.Contains(paper.Choices, choice => Equals(choice.Value, MediaSize.A4));
		Assert.Contains(paper.Choices, choice => Equals(choice.Value, MediaSize.Letter));
		Assert.DoesNotContain(paper.Choices, choice => ReferenceEquals(choice.Value, PaperOption.CustomSize));
	}

	[Fact]
	public void GivenAPrinterWithOneSizeWhenMadeThenItIsStillShown()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { MediaSizes = [MediaSize.A4], DefaultMediaSize = MediaSize.A4 });

		// Act
		PaperOption paper = setup.BuildForm().Main.Paper;

		// Assert
		Assert.True(paper.IsOffered);
		Assert.Equal(2, paper.Choices.Count);
	}

	[Fact]
	public void GivenAPrinterThatGivesOnlyARollWhenMadeThenTheCommonSizesThatFitAreOffered()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { CustomMediaSizes = [PaperChoicesTests.Roll] });

		// Act
		PaperOption paper = setup.BuildForm().Main.Paper;

		// Assert
		Assert.Contains(paper.Choices, choice => Equals(choice.Value, MediaSize.Photo4x6));
		Assert.DoesNotContain(paper.Choices, choice => Equals(choice.Value, MediaSize.A4));
		Assert.Equal(DialogStrings.PaperCustom, paper.Choices[^1].Label);
	}

	[Fact]
	public void GivenAnUnlistedSizeWhenThePrinterTakesItAsCustomThenItIsTypedIn()
	{
		// Arrange
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { MediaSizes = [MediaSize.Photo4x6], CustomMediaSizes = [PaperChoicesTests.Roll] })
			.WithStart(new PrintOptions { MediaSize = MediaSize.Custom(62, 29) });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.True(form.Main.Paper.IsCustom);
		Assert.Equal(62, form.Main.Paper.CustomWidth);
		Assert.Equal(29, form.Main.Paper.CustomHeight);
		Assert.Equal(MediaSize.Custom(62, 29), form.Build().Options!.MediaSize);
		Assert.Null(form.Notice);
	}

	[Fact]
	public void GivenAnUnlistedSizeWhenThePrinterSaysNothingThenItIsOffered()
	{
		// Arrange
		MediaSize label = MediaSize.Custom(62, 29);
		PrintFormSetupBuilder setup = new PrintFormSetupBuilder().WithStart(new PrintOptions { MediaSize = label });

		// Act
		PrintForm form = setup.BuildForm();

		// Assert
		Assert.False(form.Main.Paper.IsCustom);
		Assert.Equal(label, form.Build().Options!.MediaSize);
		Assert.Null(form.Notice);
	}

	[Theory]
	[InlineData(null, null, true)]
	[InlineData(62, 0, true)]
	[InlineData(210, 297, true)]
	[InlineData(62, 29, false)]
	public void GivenACustomSizeWhenTypedThenOnlyOneThePrinterTakesIsFine(int? width, int? height, bool isProblem)
	{
		// Arrange — the size typed for a roll up to 104 mm wide, and whether something is wrong with it
		PaperOption paper = new PrintFormSetupBuilder()
			.WithCapabilities(new PrinterCapabilities { CustomMediaSizes = [PaperChoicesTests.Roll] })
			.BuildForm().Main.Paper;
		paper.Selected = paper.Choices[^1];

		// Act
		paper.CustomWidth = width;
		paper.CustomHeight = height;

		// Assert
		Assert.Equal(isProblem, paper.FindProblem() is not null);
	}
}
