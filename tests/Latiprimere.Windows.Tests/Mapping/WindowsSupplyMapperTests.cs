using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;
using Xunit;

namespace Latiprimere.Windows.Tests.Mapping;

/// <summary>
/// The consumables a driver reports through bidirectional communication, as supplies (ADR 0066).
/// </summary>
public sealed class WindowsSupplyMapperTests
{
	[Fact]
	public void GivenConsumablesWhenMappedThenTypesAreKeywordsColoursAreGivenAndWasteIsAReceptacle()
	{
		// Arrange — a level the driver doesn't know, and a colour without a usual value
		WindowsConsumableRecord[] consumables =
		[
			new WindowsConsumableRecord { Name = "Cyan", Type = "InkCartridge", Level = 30, Color = "Cyan" },
			new WindowsConsumableRecord { Name = "Waste", Type = "WasteInk", Level = -1 },
			new WindowsConsumableRecord { Name = "Photo", Type = "Ink", Level = 120, Color = "Photo Black" },
		];

		// Act
		IReadOnlyList<PrinterSupply> supplies = WindowsSupplyMapper.ToSupplies(consumables);

		// Assert
		PrinterSupply[] expected =
		[
			new PrinterSupply { Name = "Cyan", Type = "ink-cartridge", Level = 30, Colors = ["#00FFFF"] },
			new PrinterSupply { Name = "Waste", Type = "waste-ink", IsReceptacle = true },
			new PrinterSupply { Name = "Photo", Type = "ink", Level = 100 },
		];
		Assert.Equal(expected, supplies);
	}

	[Fact]
	public void GivenAConsumableTheDriverSaysIsntInstalledWhenMappedThenItIsLeftOut()
	{
		// Arrange
		WindowsConsumableRecord[] consumables =
		[
			new WindowsConsumableRecord { Name = "Black", Type = "Ink", Level = 70, IsInstalled = true },
			new WindowsConsumableRecord { Name = "Color", Type = "Ink", IsInstalled = false },
		];

		// Act
		IReadOnlyList<PrinterSupply> supplies = WindowsSupplyMapper.ToSupplies(consumables);

		// Assert
		Assert.Equal("Black", Assert.Single(supplies).Name);
	}
}
