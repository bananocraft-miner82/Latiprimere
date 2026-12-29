using System.Runtime.InteropServices;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;
using Xunit;

namespace Latiprimere.Windows.Tests.Mapping;

/// <summary>
/// What the user changed in the driver's settings window, read back into a job's options (ADR 0096).
/// </summary>
public sealed class DriverSettingsMapperTests
{
	/// <summary>Changes a DEVMODE.</summary>
	/// <param name="devMode">The DEVMODE.</param>
	private delegate void Change(ref DevMode devMode);

	/// <summary>What the driver lists: A4 twice, with and without margins, a tray, a paper type and a resolution.</summary>
	private static readonly WindowsCapabilitiesRecord Record = new WindowsCapabilitiesRecord
	{
		Papers =
		[
			new WindowsPaperRecord { Id = 9, Name = "A4", WidthTenthsOfMillimetre = 2100, HeightTenthsOfMillimetre = 2970 },
			new WindowsPaperRecord { Id = 300, Name = "A4 borderless", WidthTenthsOfMillimetre = 2100, HeightTenthsOfMillimetre = 2970 },
			new WindowsPaperRecord { Id = 11, Name = "A5", WidthTenthsOfMillimetre = 1480, HeightTenthsOfMillimetre = 2100 },
			new WindowsPaperRecord
			{
				Id = DevModeConstants.PaperUser,
				Name = "Custom",
				WidthTenthsOfMillimetre = 1040,
				HeightTenthsOfMillimetre = 762
			}
		],
		Bins        = [new WindowsBinRecord { Id = 4, Name = "Manual" }],
		MediaTypes  = [new WindowsMediaTypeRecord { Id = 257, Name = "Labels" }],
		Resolutions = [(600, 600), (1200, 600)],
		MinExtent   = (200, 200),
		MaxExtent   = (3000, 10000)
	};

	/// <summary>Options with a typed value for everything a DEVMODE has.</summary>
	private static readonly PrintOptions Typed = new PrintOptions
	{
		Copies = 2,
		Collate = false,
		MediaSize = MediaSize.A4,
		Orientation = PageOrientation.Portrait,
		Duplex = DuplexMode.OneSided,
		ColorMode = ColorMode.Color,
		Quality = PrintQuality.High,
		InputTray = new InputTray { Id = "15", Name = "Auto" },
		MediaType = new MediaType { Id = "1", Name = "Plain" },
		VendorOptions = new Dictionary<string, string>
		{
			["windows:print-ticket"] = "<ticket/>",
			["windows:feature:psk:JobStapleAllDocuments"] = "psk:StapleTopLeft",
			["ipp:x"] = "y"
		}
	};

	[Fact]
	public void GivenNoChangeWhenAcceptedThenTheOptionsStayAndTheJobIsNotTiedToTheDriver()
	{
		// Act
		PrintOptions result = Accept(DriverSettingsMapperTests.Typed, (ref DevMode _) => { });

		// Assert
		Assert.Same(DriverSettingsMapperTests.Typed, result);
	}

	[Fact]
	public void GivenAChangeOnlyTheDriverKnowsWhenAcceptedThenTheTypedOptionsStayAndTheDevModeHoldsTheRest()
	{
		// Act — the form's name, which Latiprimere has no use for
		PrintOptions result = Accept(DriverSettingsMapperTests.Typed, (ref DevMode after) => after.Fields |= DevModeConstants.FieldFormName);

		// Assert — the ticket and the feature are in the DEVMODE already, and would undo changes if merged again
		Assert.Equal(PrintOptionKinds.VendorOptions, Compare(DriverSettingsMapperTests.Typed, result));
		Assert.Equal(["ipp:x", "windows:devmode"], result.VendorOptions.Keys.Order());
		Assert.NotNull(WindowsVendorOptions.Read(result.VendorOptions).DevMode);
	}

	[Fact]
	public void GivenEverySettingChangedWhenAcceptedThenTheTypedOptionsFollow()
	{
		// Act
		PrintOptions result = Accept(DriverSettingsMapperTests.Typed, (ref DevMode after) =>
		{
			after.Copies = 3;
			after.Collate = DevModeConstants.CollateTrue;
			after.PaperSize = 11;
			after.Orientation = DevModeConstants.OrientationLandscape;
			after.Duplex = DevModeConstants.DuplexHorizontal;
			after.Color = DevModeConstants.ColorMonochrome;
			after.PrintQuality = 1200;
			after.YResolution = 600;
			after.DefaultSource = 4;
			after.MediaType = 257;
		});

		// Assert
		Assert.Equal((3, true, "A5"), (result.Copies, result.Collate, result.MediaSize?.DisplayName));
		Assert.Equal
		(
			(PageOrientation.Landscape, DuplexMode.ShortEdge, ColorMode.Monochrome),
			(result.Orientation, result.Duplex, result.ColorMode)
		);
		Assert.Equal((PrintQuality.PrinterDefault, new PrintResolution(1200, 600)), (result.Quality, result.Resolution));
		Assert.Equal(("Manual", "Labels"), (result.InputTray?.Name, result.MediaType?.Name));
	}

	[Fact]
	public void GivenValuesWithoutANameWhenAcceptedThenTheTypedOptionsAreLeftOutSoTheDevModeDecides()
	{
		// Act — a paper, tray, type and resolution the driver doesn't list
		PrintOptions result = Accept(DriverSettingsMapperTests.Typed, (ref DevMode after) =>
		{
			after.PaperSize = 777;
			after.DefaultSource = 777;
			after.MediaType = 777;
			after.PrintQuality = 777;
		});

		// Assert
		Assert.Null(result.MediaSize);
		Assert.Null(result.InputTray);
		Assert.Null(result.MediaType);
		Assert.Null(result.Resolution);
		Assert.Equal(PrintQuality.PrinterDefault, result.Quality);
	}

	[Theory]
	[InlineData(1000, 500, true)]
	[InlineData(1000, 100, false)]
	public void GivenALabelSizeTypedWhenAcceptedThenItIsTheSizeIfTheDriverTakesIt(short width, short length, bool isTaken)
	{
		// Act
		PrintOptions result = Accept(PrintOptions.Default, (ref DevMode after) =>
		{
			after.PaperSize = DevModeConstants.PaperUser;
			after.PaperWidth = width;
			after.PaperLength = length;
		});

		// Assert
		Assert.Equal(isTaken ? 100 : null, result.MediaSize?.WidthMillimeters);
		Assert.Equal(isTaken ? 50 : null, result.MediaSize?.HeightMillimeters);
	}

	[Fact]
	public void GivenCopiesChosenOnlyInTheWindowWhenAcceptedThenItsCollatingIsUsedToo()
	{
		// Act — the driver's default is not to collate, where Latiprimere's is
		PrintOptions result = Accept(PrintOptions.Default, (ref DevMode after) => after.Copies = 2);

		// Assert
		Assert.Equal((2, false), (result.Copies, result.Collate));
	}

	[Fact]
	public void GivenABookletWhenAcceptedThenItKeepsWhatItSetsItself()
	{
		// Arrange
		PrintOptions booklet = new PrintOptions { Booklet = true };

		// Act
		PrintOptions result = Accept(booklet, (ref DevMode after) =>
		{
			after.Duplex = DevModeConstants.DuplexVertical;
			after.Orientation = DevModeConstants.OrientationLandscape;
			after.Collate = DevModeConstants.CollateTrue;
			after.Color = DevModeConstants.ColorMonochrome;
		});

		// Assert
		Assert.Equal(PrintOptionKinds.ColorMode | PrintOptionKinds.VendorOptions, Compare(booklet, result));
	}

	[Fact]
	public void GivenChangesWithANameWhenTheOptionsAreLeftOutAgainThenTheDevModeHasThePrintersDefaults()
	{
		// Act
		PrintOptions result = Accept(PrintOptions.Default, (ref DevMode after) =>
		{
			after.PaperSize = 11;
			after.Fields |= DevModeConstants.FieldFormName | DevModeConstants.FieldColor;
			after.Duplex = DevModeConstants.DuplexHorizontal;
			after.Color = DevModeConstants.ColorMonochrome;
			after.PrintQuality = 1200;
			after.YResolution = 600;
			after.DefaultSource = 4;
			after.MediaType = 257;
			after.IcmMethod = 3;
		});

		// Assert — each is a typed option, so without it the DEVMODE mustn't bring the change back; the rest stays
		DevMode kept = ReadDevMode(result);
		Assert.Equal((9, DevModeConstants.FieldPaperSize), (kept.PaperSize, kept.Fields));
		Assert.Equal((DevModeConstants.DuplexSimplex, DevModeConstants.ColorColor), (kept.Duplex, kept.Color));
		Assert.Equal((DevModeConstants.QualityHigh, 0), (kept.PrintQuality, kept.YResolution));
		Assert.Equal((15, 1u), (kept.DefaultSource, kept.MediaType));
		Assert.Equal(3u, kept.IcmMethod);
	}

	[Fact]
	public void GivenTypedOptionsWhenOnlyTheDriversOwnSettingChangesThenTheyAreNotInTheDevModeEither()
	{
		// Arrange — black and white was typed before the window opened, so the DEVMODE it starts from has it
		DevMode start = MakeDevMode();
		DevMode before = start;
		before.Color = DevModeConstants.ColorMonochrome;
		DevMode after = before;
		after.IcmMethod = 3;

		// Act
		PrintOptions result = DriverSettingsMapper.AddTo
		(
			new PrintOptions { ColorMode = ColorMode.Monochrome },
			new DriverSettings(ToBytes(start), ToBytes(before), ToBytes(after)),
			DriverSettingsMapperTests.Record
		);

		// Assert
		Assert.Equal(ColorMode.Monochrome, result.ColorMode);
		Assert.Equal(DevModeConstants.ColorColor, ReadDevMode(result).Color);
	}

	[Theory]
	[InlineData((short)300, "A4 borderless")]
	[InlineData((short)777, null)]
	public void GivenPaperOnlyTheDevModeTellsApartWhenAcceptedThenItStaysThere(short paperId, string? size)
	{
		// Act — A4 without margins, or a paper the driver doesn't list
		PrintOptions result = Accept(PrintOptions.Default, (ref DevMode after) => after.PaperSize = paperId);

		// Assert
		Assert.Equal((size, paperId), (result.MediaSize?.DisplayName, ReadDevMode(result).PaperSize));
	}

	[Theory]
	[InlineData((short)300, (short)300)]
	[InlineData((short)11, (short)9)]
	[InlineData(null, (short)9)]
	public void GivenASizeListedTwiceWhenTheDriversSettingsHaveOneOfThemThenItIsKept(short? chosen, short expected)
	{
		// Act
		short? paperId = WindowsCapabilitiesMapper.FindPaperId(DriverSettingsMapperTests.Record, MediaSize.A4.Name, chosen);

		// Assert — borderless A4 isn't turned into A4 with margins
		Assert.Equal(expected, paperId);
	}

	/// <summary>Accepts the window after a change, from a DEVMODE with private data.</summary>
	private static PrintOptions Accept(PrintOptions options, Change change)
	{
		DevMode devMode = MakeDevMode();
		byte[] before = ToBytes(devMode);
		change(ref devMode);

		return DriverSettingsMapper.AddTo(options, new DriverSettings(before, before, ToBytes(devMode)), DriverSettingsMapperTests.Record);
	}

	/// <summary>Reads the DEVMODE a job's options have.</summary>
	private static DevMode ReadDevMode(PrintOptions options)
	{
		return MemoryMarshal.Read<DevMode>(Convert.FromBase64String(options.VendorOptions["windows:devmode"]));
	}

	/// <summary>Makes a driver's default DEVMODE.</summary>
	private static DevMode MakeDevMode()
	{
		return new DevMode
		{
			Size = (ushort)Marshal.SizeOf<DevMode>(),
			DriverExtra = 4,
			Fields = DevModeConstants.FieldPaperSize,
			Copies = 1,
			PaperSize = 9,
			Orientation = DevModeConstants.OrientationPortrait,
			Duplex = DevModeConstants.DuplexSimplex,
			Color = DevModeConstants.ColorColor,
			PrintQuality = DevModeConstants.QualityHigh,
			DefaultSource = 15,
			MediaType = 1
		};
	}

	/// <summary>Writes a DEVMODE, with four bytes of the driver's own after it.</summary>
	private static byte[] ToBytes(DevMode devMode)
	{
		return [.. MemoryMarshal.AsBytes(new ReadOnlySpan<DevMode>(in devMode)), 1, 2, 3, 4];
	}

	/// <summary>Finds which of the settings a DEVMODE has differ.</summary>
	private static PrintOptionKinds Compare(PrintOptions first, PrintOptions second)
	{
		PrintOptionKinds kinds = first.VendorOptions.SequenceEqual(second.VendorOptions)
			? PrintOptionKinds.None
			: PrintOptionKinds.VendorOptions;


		// The colour is the only typed setting these tests change
		kinds |= first.ColorMode != second.ColorMode ? PrintOptionKinds.ColorMode : PrintOptionKinds.None;
		Assert.Equal((first.Copies, first.Collate), (second.Copies, second.Collate));
		Assert.Equal((first.Duplex, first.Orientation), (second.Duplex, second.Orientation));
		Assert.Equal((first.MediaSize, first.MediaType, first.InputTray), (second.MediaSize, second.MediaType, second.InputTray));
		Assert.Equal((first.Quality, first.Resolution), (second.Quality, second.Resolution));

		return kinds;
	}
}
