using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;
using Xunit;

namespace Latiprimere.Windows.Tests.Mapping;

public sealed class WindowsCapabilitiesMapperTests
{
	[Fact]
	public void GivenSizeTheDriverListsWhenFindPaperIdThenReturnsItsNumber()
	{
		// Arrange — A4 listed in landscape, as some drivers do, still has the portrait name
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Papers = new[]
			{
				WindowsCapabilitiesMapperTests.Paper(1, "Letter", 2159, 2794),
				WindowsCapabilitiesMapperTests.Paper(77, "A4 Rotated", 2970, 2100),
			}
		};

		// Act
		short? paperId = WindowsCapabilitiesMapper.FindPaperId(record, "iso_a4_210x297mm");

		// Assert
		Assert.Equal((short)77, paperId);
	}

	[Fact]
	public void GivenSizeListedTwiceWhenFindPaperIdThenReturnsTheFirstAsCapabilitiesDo()
	{
		// Arrange — DMPAPER 1 is Letter, 75 Letter Rotated
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Papers = new[]
			{
				WindowsCapabilitiesMapperTests.Paper(1, "Letter", 2159, 2794),
				WindowsCapabilitiesMapperTests.Paper(75, "Letter Rotated", 2794, 2159),
			}
		};

		// Act
		short? paperId = WindowsCapabilitiesMapper.FindPaperId(record, "na_letter_8.5x11in");

		// Assert
		Assert.Equal((short)1, paperId);
	}

	[Fact]
	public void GivenCustomSizeWhenFindPaperIdThenMatchesItsCustomName()
	{
		// Arrange — a 100 × 150 mm label, which has no standard name
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Papers = new[] { WindowsCapabilitiesMapperTests.Paper(300, "Label", 1000, 1500) }
		};

		string name = WindowsCapabilitiesMapper.ToCapabilities(record).MediaSizes[0].Name;

		// Act
		short? paperId = WindowsCapabilitiesMapper.FindPaperId(record, name);

		// Assert
		Assert.Equal((short)300, paperId);
	}

	[Fact]
	public void GivenSizeTheDriverDoesNotListWhenFindPaperIdThenReturnsNull()
	{
		// Arrange
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Papers = new[] { WindowsCapabilitiesMapperTests.Paper(1, "Letter", 2159, 2794) }
		};

		// Act
		short? paperId = WindowsCapabilitiesMapper.FindPaperId(record, "iso_a4_210x297mm");

		// Assert
		Assert.Null(paperId);
	}

	[Theory]
	[InlineData("257", (short)257)]
	[InlineData("4", (short)4)]
	public void GivenTrayTheDriverListsWhenFindBinIdThenReturnsItsNumber(string trayId, short expectedBinId)
	{
		// Arrange — a driver's own tray number and a standard one (provided by InlineData above)
		WindowsCapabilitiesRecord record = WindowsCapabilitiesMapperTests.TwoBins();

		// Act
		short? binId = WindowsCapabilitiesMapper.FindBinId(record, trayId);

		// Assert
		Assert.Equal(expectedBinId, binId);
	}

	[Theory]
	[InlineData("7")]
	[InlineData("by-pass-tray")]
	[InlineData("-4")]
	[InlineData(" 4")]
	[InlineData("99999")]
	[InlineData("")]
	public void GivenTrayTheDriverDoesNotListWhenFindBinIdThenReturnsNull(string trayId)
	{
		// Arrange — an unlisted number, an IPP keyword, and IDs that aren't bin numbers (provided by InlineData above)
		WindowsCapabilitiesRecord record = WindowsCapabilitiesMapperTests.TwoBins();

		// Act
		short? binId = WindowsCapabilitiesMapper.FindBinId(record, trayId);

		// Assert
		Assert.Null(binId);
	}

	[Fact]
	public void GivenColourDuplexPrinterWhenMappedThenReadsAllCoreCapabilities()
	{
		// Arrange — values as an inkjet driver reports them (DMPAPER 1 = Letter, 9 = A4; DMBIN 7 = auto)
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Papers = new[]
			{
				WindowsCapabilitiesMapperTests.Paper(1, "Letter", 2159, 2794),
				WindowsCapabilitiesMapperTests.Paper(9, "A4", 2100, 2970),
			},
			Bins = new[]
			{
				new WindowsBinRecord { Id = 7, Name = "Automatically Select" },
				new WindowsBinRecord { Id = 4, Name = "Manual Feed" },
			},
			CanDuplex         = true,
			IsColorDevice     = true,
			MaxCopies         = 99,
			CanPrintLandscape = true,
			DefaultPaperId    = 9,
			DefaultDuplex     = 2,
			DefaultColor      = 2
		};

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal
		(
			new[] { "na_letter_8.5x11in", "iso_a4_210x297mm" },
			capabilities.MediaSizes.Select(size => size.Name)
		);

		Assert.Equal("A4", capabilities.DefaultMediaSize?.DisplayName);

		Assert.Equal
		(
			new[] { DuplexMode.OneSided, DuplexMode.LongEdge, DuplexMode.ShortEdge },
			capabilities.DuplexModes
		);

		Assert.Equal(DuplexMode.LongEdge, capabilities.DefaultDuplexMode);
		// Latiprimere renders black and white, checks each page for auto, and turns pages for the reverse orientations
		Assert.Equal(new[] { ColorMode.Monochrome, ColorMode.Color, ColorMode.Auto, ColorMode.BiLevel }, capabilities.ColorModes);
		Assert.Equal(ColorMode.Color, capabilities.DefaultColorMode);
		Assert.Equal(99, capabilities.MaxCopies);
		Assert.Equal
		(
			new[] { PageOrientation.Portrait, PageOrientation.Landscape, PageOrientation.ReverseLandscape, PageOrientation.ReversePortrait },
			capabilities.Orientations
		);
		Assert.Equal(new[] { "7", "4" }, capabilities.InputTrays.Select(tray => tray.Id));
		Assert.Equal("Manual Feed", capabilities.InputTrays[1].Name);
	}

	[Theory]
	[InlineData(1, DuplexMode.OneSided)]
	[InlineData(2, DuplexMode.LongEdge)]
	[InlineData(3, DuplexMode.ShortEdge)]
	[InlineData(0, null)]
	[InlineData(4, null)]
	public void GivenDriverDuplexDefaultWhenMappedThenMapsDefaultDuplexMode(short defaultDuplex, DuplexMode? expected)
	{
		// Arrange — DEVMODE's dmDuplex (DMDUP_SIMPLEX, _VERTICAL, _HORIZONTAL, or unset or unknown) and the mode
		// expected (provided by InlineData above)
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord { CanDuplex = true, DefaultDuplex = defaultDuplex };

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal(expected, capabilities.DefaultDuplexMode);
	}

	[Theory]
	[InlineData(1, ColorMode.Monochrome)]
	[InlineData(2, ColorMode.Color)]
	[InlineData(0, null)]
	[InlineData(3, null)]
	public void GivenDriverColourDefaultWhenMappedThenMapsDefaultColourMode(short defaultColor, ColorMode? expected)
	{
		// Arrange — DEVMODE's dmColor (DMCOLOR_MONOCHROME, _COLOR, or unset or unknown) and the mode expected
		// (provided by InlineData above)
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord { IsColorDevice = true, DefaultColor = defaultColor };

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal(expected, capabilities.DefaultColorMode);
	}

	[Fact]
	public void GivenSimplePrinterWhenMappedThenOffersOnlyOneSidedMonochromePortrait()
	{
		// Arrange — a driver that can't duplex, colour or rotate, and sets no defaults
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord();

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal(new[] { DuplexMode.OneSided }, capabilities.DuplexModes);
		Assert.Equal(new[] { ColorMode.Monochrome, ColorMode.BiLevel }, capabilities.ColorModes);
		Assert.Equal(new[] { PageOrientation.Portrait, PageOrientation.ReversePortrait }, capabilities.Orientations);
		Assert.Null(capabilities.DefaultMediaSize);
		Assert.Null(capabilities.DefaultDuplexMode);
		Assert.Null(capabilities.DefaultColorMode);
		Assert.Null(capabilities.MaxCopies);
	}

	[Fact]
	public void GivenRotatedAndUnusualSizesWhenMappedThenNamesThemInPortraitAndDropsDuplicates()
	{
		// Arrange — "Letter Rotated" is Letter in landscape; 100 x 200 mm has no standard name
		WindowsCapabilitiesRecord record = new WindowsCapabilitiesRecord
		{
			Papers = new[]
			{
				WindowsCapabilitiesMapperTests.Paper(1, "Letter", 2159, 2794),
				WindowsCapabilitiesMapperTests.Paper(75, "Letter Rotated", 2794, 2159),
				WindowsCapabilitiesMapperTests.Paper(256, "Label", 2000, 1000),
				WindowsCapabilitiesMapperTests.Paper(70, "A6", 1050, 1480),
			}
		};

		// Act
		PrinterCapabilities capabilities = WindowsCapabilitiesMapper.ToCapabilities(record);

		// Assert
		Assert.Equal
		(
			new[] { "na_letter_8.5x11in", "custom_100x200mm_100x200mm", "iso_a6_105x148mm" },
			capabilities.MediaSizes.Select(size => size.Name)
		);

		MediaSize label = capabilities.MediaSizes[1];
		Assert.Equal("Label", label.DisplayName);
		Assert.Equal(100.0, label.WidthMillimeters);
		Assert.Equal(200.0, label.HeightMillimeters);
	}

	/// <summary>
	/// Creates capabilities with a standard tray (DMBIN 4, manual feed) and a driver's own (257).
	/// </summary>
	/// <returns>The capabilities.</returns>
	private static WindowsCapabilitiesRecord TwoBins()
	{
		return new WindowsCapabilitiesRecord
		{
			Bins = new[]
			{
				new WindowsBinRecord { Id = 4, Name = "Manual Feed" },
				new WindowsBinRecord { Id = 257, Name = "Tray 1" },
			}
		};
	}

	/// <summary>
	/// Creates a driver paper size.
	/// </summary>
	/// <param name="id">The DMPAPER_* identifier.</param>
	/// <param name="name">The driver's name.</param>
	/// <param name="width">The width in tenths of a millimetre.</param>
	/// <param name="height">The height in tenths of a millimetre.</param>
	/// <returns>The paper.</returns>
	private static WindowsPaperRecord Paper(short id, string name, int width, int height)
	{
		return new WindowsPaperRecord
		{
			Id                       = id,
			Name                     = name,
			WidthTenthsOfMillimetre  = width,
			HeightTenthsOfMillimetre = height
		};
	}
}
