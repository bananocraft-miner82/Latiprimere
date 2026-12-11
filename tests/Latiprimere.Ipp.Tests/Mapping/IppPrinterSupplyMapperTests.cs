using System.Text;
using Latiprimere.Ipp.Mapping;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests.Mapping;

/// <summary>
/// A printer's supplies read from <c>printer-supply</c> or CUPS's <c>marker-*</c> attributes (ADR 0066).
/// </summary>
public sealed class IppPrinterSupplyMapperTests
{
	[Fact]
	public void GivenIppeveprintersSuppliesWhenReadThenEachIsNamedWithItsLevelTypeAndColour()
	{
		// Arrange — as ippeveprinter reports them, captured 2026-11-20, and as SharpIppNext reads octet strings
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "printer-supply", new OctetString("index=1;class=receptacleThatIsFilled;type=wasteToner;unit=percent;maxcapacity=100;level=25;colorantname=unknown;")),
			new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, string.Empty, new OctetString("index=2;class=supplyThatIsConsumed;type=toner;unit=percent;maxcapacity=100;level=75;colorantname=black;")),
			new IppAttribute(Tag.TextWithoutLanguage, "printer-supply-description", "Toner Waste Tank"),
			new IppAttribute(Tag.TextWithoutLanguage, string.Empty, "Black Toner"),
		];

		// Act
		IReadOnlyList<PrinterSupply> supplies = IppPrinterSupplyMapperTests.Read(attributes);

		// Assert
		PrinterSupply[] expected =
		[
			new PrinterSupply { Name = "Toner Waste Tank", Type = "waste-toner", Level = 25, IsReceptacle = true },
			new PrinterSupply { Name = "Black Toner", Type = "toner", Level = 75, Colors = ["#000000"] },
		];
		Assert.Equal(expected, supplies);
	}

	[Theory]
	[InlineData("type=paper;unit=sheets;maxcapacity=600;level=150;", 25)]
	[InlineData("type=toner;unit=tenthsOfGrams;maxcapacity=3000;level=2999;", 100)]
	[InlineData("type=toner;unit=percent;level=40;", 40)]
	[InlineData("type=toner;unit=percent;maxcapacity=-2;level=40;", 40)]
	[InlineData("type=toner;unit=sheets;level=40;", null)]
	[InlineData("type=toner;unit=percent;maxcapacity=100;level=-2;", null)]
	[InlineData("type=toner;unit=percent;maxcapacity=100;level=-3;", null)]
	[InlineData("type=toner;unit=percent;maxcapacity=100;level=130;", 100)]
	public void GivenASupplysLevelInAUnitWhenReadThenItIsInPercentOrUnknown(string entry, int? expectedLevel)
	{
		// Arrange — the entry and its level in percent (provided by InlineData above); -2 is unknown, -3 "some remaining"
		List<IppAttribute> attributes = [new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "printer-supply", entry)];

		// Act
		IReadOnlyList<PrinterSupply> supplies = IppPrinterSupplyMapperTests.Read(attributes);

		// Assert
		Assert.Equal(expectedLevel, Assert.Single(supplies).Level);
	}

	[Fact]
	public void GivenAMalformedSupplyEntryWhenReadThenItIsLeftOutAndTheOthersAreRead()
	{
		// Arrange — an entry without fields, one with neither a type nor a level, and one as octets
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "printer-supply", "not a supply"),
			new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, string.Empty, "index=2;unit=percent;"),
			new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, string.Empty, Encoding.UTF8.GetBytes("index=3;type=inkCartridge;level=60;unit=percent;colorantname=cyan;")),
		];

		// Act
		IReadOnlyList<PrinterSupply> supplies = IppPrinterSupplyMapperTests.Read(attributes);

		// Assert — without a description, the type names it
		Assert.Equal(new PrinterSupply { Name = "ink-cartridge", Type = "ink-cartridge", Level = 60, Colors = ["#00FFFF"] }, Assert.Single(supplies));
	}

	[Fact]
	public void GivenOnlyCupssMarkersWhenReadThenEachMarkerIsASupply()
	{
		// Arrange — a tri-colour cartridge, a level the printer doesn't know, and a waste tank
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.NameWithoutLanguage, "marker-names", "Black Cartridge"),
			new IppAttribute(Tag.NameWithoutLanguage, string.Empty, "Tri-color Cartridge"),
			new IppAttribute(Tag.NameWithoutLanguage, string.Empty, "Waste Ink"),
			new IppAttribute(Tag.Keyword, "marker-types", "ink-cartridge"),
			new IppAttribute(Tag.Keyword, string.Empty, "ink-cartridge"),
			new IppAttribute(Tag.Keyword, string.Empty, "waste-ink"),
			new IppAttribute(Tag.NameWithoutLanguage, "marker-colors", "#000000"),
			new IppAttribute(Tag.NameWithoutLanguage, string.Empty, "#00ffff#FF00FF#FFFF00"),
			new IppAttribute(Tag.NameWithoutLanguage, string.Empty, "none"),
			new IppAttribute(Tag.Integer, "marker-levels", 80),
			new IppAttribute(Tag.Integer, string.Empty, -1),
			new IppAttribute(Tag.Integer, string.Empty, 10),
		];

		// Act
		IReadOnlyList<PrinterSupply> supplies = IppPrinterSupplyMapperTests.Read(attributes);

		// Assert
		PrinterSupply[] expected =
		[
			new PrinterSupply { Name = "Black Cartridge", Type = "ink-cartridge", Level = 80, Colors = ["#000000"] },
			new PrinterSupply { Name = "Tri-color Cartridge", Type = "ink-cartridge", Colors = ["#00FFFF", "#FF00FF", "#FFFF00"] },
			new PrinterSupply { Name = "Waste Ink", Type = "waste-ink", Level = 10, IsReceptacle = true },
		];
		Assert.Equal(expected, supplies);
	}

	[Fact]
	public void GivenBothPrinterSupplyAndMarkersWhenReadThenOnlyPrinterSupplyIsUsed()
	{
		// Arrange
		List<IppAttribute> attributes =
		[
			new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "printer-supply", "type=toner;unit=percent;maxcapacity=100;level=50;"),
			new IppAttribute(Tag.TextWithoutLanguage, "printer-supply-description", "Black Toner"),
			new IppAttribute(Tag.NameWithoutLanguage, "marker-names", "Black Toner"),
			new IppAttribute(Tag.Keyword, "marker-types", "toner"),
			new IppAttribute(Tag.Integer, "marker-levels", 50),
		];

		// Act
		IReadOnlyList<PrinterSupply> supplies = IppPrinterSupplyMapperTests.Read(attributes);

		// Assert
		Assert.Equal(new PrinterSupply { Name = "Black Toner", Type = "toner", Level = 50 }, Assert.Single(supplies));
	}

	[Fact]
	public void GivenAPrinterThatReportsNoSuppliesWhenReadThenThereAreNone()
	{
		// Arrange
		List<IppAttribute> attributes = [new IppAttribute(Tag.Keyword, "printer-state-reasons", "none")];

		// Act
		IReadOnlyList<PrinterSupply> supplies = IppPrinterSupplyMapperTests.Read(attributes);

		// Assert
		Assert.Empty(supplies);
	}

	[Theory]
	[InlineData("wasteToner", "waste-toner")]
	[InlineData("inkCartridge", "ink-cartridge")]
	[InlineData("opc", "opc")]
	[InlineData("toner", "toner")]
	[InlineData("ink-cartridge", "ink-cartridge")]
	[InlineData("unknown", "other")]
	[InlineData("", "other")]
	[InlineData(null, "other")]
	public void GivenAPrinterMibSupplyTypeWhenWrittenAsAKeywordThenItIsHyphenated(string? type, string expected)
	{
		// Arrange — the type and its keyword (provided by InlineData above)

		// Act
		string keyword = IppPrinterSupplyMapper.ToKeyword(type);

		// Assert
		Assert.Equal(expected, keyword);
	}

	/// <summary>
	/// Reads supplies from raw attributes, as a status read does.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The supplies.</returns>
	private static IReadOnlyList<PrinterSupply> Read(List<IppAttribute> attributes)
	{
		return IppPrinterSupplyMapper.ReadSupplies(IppVendorOptionMapper.GroupTopLevel(attributes));
	}
}
