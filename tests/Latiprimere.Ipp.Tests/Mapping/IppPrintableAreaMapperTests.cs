using Latiprimere.Ipp.Mapping;
using SharpIpp.Protocol.Models;
using Xunit;
using IppMediaSize = SharpIpp.Protocol.Models.MediaSize;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.Ipp.Tests.Mapping;

/// <summary>
/// Printable areas from <c>media-col-database</c> and <c>media-*-margin-supported</c>, and borderless jobs'
/// <c>media-col</c> (ADR 0061).
/// </summary>
public sealed class IppPrintableAreaMapperTests
{
	private static readonly Latiprimere.MediaSize A4 = PwgMediaNames.ToMediaSize("iso_a4_210x297mm")!;

	private static readonly Latiprimere.MediaSize Photo = PwgMediaNames.ToMediaSize("na_index-4x6_4x6in")!;

	private static readonly Latiprimere.MediaSize Letter = PwgMediaNames.ToMediaSize("na_letter_8.5x11in")!;

	[Fact]
	public void GivenASizeInTwoTraysWhenReadThenItsMarginsAreTheLargestOnEachSide()
	{
		// Arrange: one tray keeps more at the bottom, the other more at the sides
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(21000, 29700, top: 300, bottom: 1600, left: 300, right: 300),
			IppPrintableAreaMapperTests.Entry(21000, 29700, top: 300, bottom: 500, left: 423, right: 423)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.A4]);

		// Assert
		PrintableArea area = Assert.Single(areas);
		Assert.Equal("iso_a4_210x297mm", area.Size.Name);
		Assert.Equal(new PageMargins { TopMillimeters = 3, BottomMillimeters = 16, LeftMillimeters = 4.23, RightMillimeters = 4.23 }, area.Margins);
		Assert.False(area.CanPrintBorderless);
	}

	[Fact]
	public void GivenASizeWithABorderlessEntryWhenReadThenItCanPrintBorderlessAndKeepsItsOtherMargins()
	{
		// Arrange: 4x6 inches, 10160 by 15240 hundredths, with and without margins
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(10160, 15240, top: 0, bottom: 0, left: 0, right: 0),
			IppPrintableAreaMapperTests.Entry(10160, 15240, top: 330, bottom: 330, left: 330, right: 330)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.Photo]);

		// Assert
		PrintableArea area = Assert.Single(areas);
		Assert.True(area.CanPrintBorderless);
		Assert.Equal(3.3, area.Margins.TopMillimeters, 6);
		Assert.Equal(3.3, area.Margins.RightMillimeters, 6);
	}

	[Fact]
	public void GivenOnlyABorderlessEntryWhenReadThenItsMarginsAreNone()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(10160, 15240, top: 0, bottom: 0, left: 0, right: 0)
		);

		// Act
		PrintableArea area = Assert.Single(IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.Photo]));

		// Assert
		Assert.Equal(PageMargins.None, area.Margins);
		Assert.True(area.CanPrintBorderless);
	}

	[Fact]
	public void GivenEntriesForSizesNotListedRangesAndMissingMarginsWhenReadThenTheyAreSkipped()
	{
		// Arrange: a size the printer doesn't list, a range of custom sizes, and an entry without its margins
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(29700, 42000, top: 300, bottom: 300, left: 300, right: 300),
			new MediaCol
			{
				MediaSize         = IppPrintableAreaMapperTests.Size(new IppRange(7620, 21590), new IppRange(12700, 35560)),
				MediaTopMargin    = new IppValue<int>(0),
				MediaBottomMargin = new IppValue<int>(0),
				MediaLeftMargin   = new IppValue<int>(0),
				MediaRightMargin  = new IppValue<int>(0)
			},
			new MediaCol { MediaSize = IppPrintableAreaMapperTests.Size(new IppRange(21590, 21590), new IppRange(27940, 27940)) }
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas
		(
			attributes,
			[IppPrintableAreaMapperTests.A4, IppPrintableAreaMapperTests.Letter]
		);

		// Assert: A4 has no entry, Letter's has no margins, and the range is no size
		Assert.Empty(areas);
	}

	[Fact]
	public void GivenAnEntryAHundredthAwayWhenReadThenItStillMatches()
	{
		// Arrange: Letter is 215.9 by 279.4 mm, which a printer may round either way
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(21589, 27941, top: 423, bottom: 423, left: 423, right: 423)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.Letter]);

		// Assert
		Assert.Equal(4.23, Assert.Single(areas).Margins.BottomMillimeters, 6);
	}

	[Fact]
	public void GivenACupsPpdQueuesA4InWholePointsWhenReadThenItMatchesA4()
	{
		// Arrange: a PPD gives A4 as 595 by 842 points, which CUPS lists as 20990 by 29704 hundredths
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(20990, 29704, top: 423, bottom: 423, left: 423, right: 423)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.A4]);

		// Assert
		PrintableArea area = Assert.Single(areas);
		Assert.Equal("iso_a4_210x297mm", area.Size.Name);
		Assert.Equal(4.23, area.Margins.LeftMillimeters, 6);
	}

	[Fact]
	public void GivenAnEntryMoreThanHalfAMillimetreAwayWhenReadThenItDoesntMatch()
	{
		// Arrange: 211 mm wide is another size, not A4
		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(21051, 29700, top: 423, bottom: 423, left: 423, right: 423)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.A4]);

		// Assert
		Assert.Empty(areas);
	}

	[Fact]
	public void GivenTwoListedSizesCloseTogetherWhenReadThenEachEntryGoesToTheNearest()
	{
		// Arrange: 195 by 270 mm and 195.4 by 270 mm, each within half a millimetre of both
		Latiprimere.MediaSize near = new Latiprimere.MediaSize { Name = "om_16k_195x270mm", DisplayName = "16K", WidthMillimeters = 195, HeightMillimeters = 270 };
		Latiprimere.MediaSize other = new Latiprimere.MediaSize { Name = "om_other_195.4x270mm", DisplayName = "Other", WidthMillimeters = 195.4, HeightMillimeters = 270 };

		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(19501, 27000, top: 300, bottom: 300, left: 300, right: 300),
			IppPrintableAreaMapperTests.Entry(19539, 27000, top: 0, bottom: 0, left: 0, right: 0)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [near, other]);

		// Assert: the bordered entry is 195's, the borderless one the other's
		Assert.Equal(2, areas.Count);
		Assert.False(areas.Single(area => area.Size == near).CanPrintBorderless);
		Assert.Equal(3, areas.Single(area => area.Size == near).Margins.TopMillimeters, 6);
		Assert.True(areas.Single(area => area.Size == other).CanPrintBorderless);
		Assert.Equal(PageMargins.None, areas.Single(area => area.Size == other).Margins);
	}

	[Fact]
	public void GivenOneOfTwoSizesCloseTogetherAskedAboutAloneWhenReadThenItHasTheSameAreaAsAmongAll()
	{
		// Arrange: as above, but asking about 195 by 270 mm alone, as GetPrintableAreaAsync and the layout of images
		// and text do, with every listed size given to share the entries among
		Latiprimere.MediaSize near = new Latiprimere.MediaSize { Name = "om_16k_195x270mm", DisplayName = "16K", WidthMillimeters = 195, HeightMillimeters = 270 };
		Latiprimere.MediaSize other = new Latiprimere.MediaSize { Name = "om_other_195.4x270mm", DisplayName = "Other", WidthMillimeters = 195.4, HeightMillimeters = 270 };

		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(19501, 27000, top: 300, bottom: 300, left: 300, right: 300),
			IppPrintableAreaMapperTests.Entry(19539, 27000, top: 0, bottom: 0, left: 0, right: 0)
		);

		// Act
		PrintableArea amongAll = IppPrintableAreaMapper.ToPrintableAreas(attributes, [near, other]).Single(area => area.Size == near);
		PrintableArea alone = Assert.Single(IppPrintableAreaMapper.ToPrintableAreas(attributes, [near], [near, other]));

		// Assert: the borderless entry stays the other size's
		Assert.Equal(amongAll, alone);
		Assert.False(alone.CanPrintBorderless);
	}

	[Fact]
	public void GivenTwoListedNamesOfTheSameSizeWhenReadThenBothHaveTheEntry()
	{
		// Arrange: two names for 210 by 297 mm
		Latiprimere.MediaSize alias = new Latiprimere.MediaSize { Name = "om_a4-alias_210x297mm", DisplayName = "A4 (other)", WidthMillimeters = 210, HeightMillimeters = 297 };

		PrinterDescriptionAttributes attributes = IppPrintableAreaMapperTests.WithDatabase
		(
			IppPrintableAreaMapperTests.Entry(21000, 29700, top: 423, bottom: 423, left: 423, right: 423)
		);

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.A4, alias]);

		// Assert
		Assert.Equal(2, areas.Count);
	}

	[Fact]
	public void GivenOnlyMarginsSupportedWhenReadThenEverySizeHasTheLargestAndCanPrintBorderlessIfEverySideListsZero()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			MediaTopMarginSupported    = new IppValue<int[]>([0, 423]),
			MediaBottomMarginSupported = new IppValue<int[]>([423, 0]),
			MediaLeftMarginSupported   = new IppValue<int[]>([0, 318]),
			MediaRightMarginSupported  = new IppValue<int[]>([0, 318])
		};

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas
		(
			attributes,
			[IppPrintableAreaMapperTests.A4, IppPrintableAreaMapperTests.Letter]
		);

		// Assert
		Assert.Equal(2, areas.Count);
		Assert.All(areas, area => Assert.True(area.CanPrintBorderless));
		Assert.All(areas, area => Assert.Equal(new PageMargins { TopMillimeters = 4.23, BottomMillimeters = 4.23, LeftMillimeters = 3.18, RightMillimeters = 3.18 }, area.Margins));
	}

	[Fact]
	public void GivenMarginsSupportedWithASideWithoutZeroWhenReadThenItCantPrintBorderless()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			MediaTopMarginSupported    = new IppValue<int[]>([0, 423]),
			MediaBottomMarginSupported = new IppValue<int[]>([1270]),
			MediaLeftMarginSupported   = new IppValue<int[]>([0, 318]),
			MediaRightMarginSupported  = new IppValue<int[]>([0, 318])
		};

		// Act
		PrintableArea area = Assert.Single(IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.A4]));

		// Assert
		Assert.False(area.CanPrintBorderless);
		Assert.Equal(12.7, area.Margins.BottomMillimeters, 6);
	}

	[Fact]
	public void GivenNoMarginsAtAllWhenReadThenThereAreNoAreas()
	{
		// Arrange: three of the four is not enough to say
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes
		{
			MediaTopMarginSupported    = new IppValue<int[]>([423]),
			MediaBottomMarginSupported = new IppValue<int[]>([423]),
			MediaLeftMarginSupported   = new IppValue<int[]>([423])
		};

		// Act
		List<PrintableArea> areas = IppPrintableAreaMapper.ToPrintableAreas(attributes, [IppPrintableAreaMapperTests.A4]);

		// Assert
		Assert.Empty(areas);
	}

	[Fact]
	public void GivenBorderlessWithASizeWhenToJobTemplateAttributesThenMediaColHasTheSizeAndZeroMargins()
	{
		// Arrange
		PrintOptions options = new PrintOptions { MediaSize = IppPrintableAreaMapperTests.Photo, Borderless = true };

		// Act
		JobTemplateAttributes attributes = IppJobTemplateMapper.ToJobTemplateAttributes(options);

		// Assert: media and media-col can't both be sent
		Assert.Null(attributes.Media);
		MediaCol mediaCol = Assert.NotNull(attributes.MediaCol).Value;
		Assert.Equal(new IppRange(10160, 10160), mediaCol.MediaSize?.Value.XDimension?.Value);
		Assert.Equal(0, mediaCol.MediaTopMargin?.Value);
		Assert.Equal(0, mediaCol.MediaBottomMargin?.Value);
		Assert.Equal(0, mediaCol.MediaLeftMargin?.Value);
		Assert.Equal(0, mediaCol.MediaRightMargin?.Value);
	}

	[Fact]
	public void GivenNoBorderlessWhenToJobTemplateAttributesThenNoMarginsAreSent()
	{
		// Arrange: a tray takes the size into media-col, but margins only go when asked for
		PrintOptions options = new PrintOptions
		{
			MediaSize = IppPrintableAreaMapperTests.A4,
			InputTray = new InputTray { Id = "tray-1", Name = "Tray 1" }
		};

		// Act
		JobTemplateAttributes attributes = IppJobTemplateMapper.ToJobTemplateAttributes(options);

		// Assert
		MediaCol mediaCol = Assert.NotNull(attributes.MediaCol).Value;
		Assert.Null(mediaCol.MediaTopMargin);
		Assert.Null(mediaCol.MediaBottomMargin);
		Assert.Null(mediaCol.MediaLeftMargin);
		Assert.Null(mediaCol.MediaRightMargin);
	}

	/// <summary>
	/// Makes attributes with a <c>media-col-database</c>.
	/// </summary>
	/// <param name="entries">Its entries.</param>
	/// <returns>The attributes.</returns>
	internal static PrinterDescriptionAttributes WithDatabase(params MediaCol[] entries)
	{
		return new PrinterDescriptionAttributes { MediaColDatabase = new IppValue<MediaCol[]>(entries) };
	}

	/// <summary>
	/// Makes a <c>media-col-database</c> entry for one size, in hundredths of a millimetre.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <param name="top">The top margin.</param>
	/// <param name="bottom">The bottom margin.</param>
	/// <param name="left">The left margin.</param>
	/// <param name="right">The right margin.</param>
	/// <returns>The entry.</returns>
	internal static MediaCol Entry(int width, int height, int top, int bottom, int left, int right)
	{
		return new MediaCol
		{
			MediaSize         = IppPrintableAreaMapperTests.Size(new IppRange(width, width), new IppRange(height, height)),
			MediaTopMargin    = new IppValue<int>(top),
			MediaBottomMargin = new IppValue<int>(bottom),
			MediaLeftMargin   = new IppValue<int>(left),
			MediaRightMargin  = new IppValue<int>(right)
		};
	}

	/// <summary>
	/// Makes a <c>media-size</c>.
	/// </summary>
	/// <param name="x">Its width.</param>
	/// <param name="y">Its height.</param>
	/// <returns>The size.</returns>
	private static IppValue<IppMediaSize> Size(IppRange x, IppRange y)
	{
		return new IppValue<IppMediaSize>
		(
			new IppMediaSize { XDimension = new IppValue<IppRange>(x), YDimension = new IppValue<IppRange>(y) }
		);
	}
}
