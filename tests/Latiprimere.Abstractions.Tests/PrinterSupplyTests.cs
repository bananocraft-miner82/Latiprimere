using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// A printer's supply, compared by value, its colours in order (ADR 0066).
/// </summary>
public sealed class PrinterSupplyTests
{
	[Fact]
	public void GivenTwoSuppliesWithTheSameValuesInDifferentListsWhenComparedThenTheyAreEqual()
	{
		// Arrange
		PrinterSupply first = new PrinterSupply { Name = "Color", Type = "ink-cartridge", Level = 80, Colors = ["#00FFFF", "#FF00FF", "#FFFF00"] };
		PrinterSupply second = new PrinterSupply { Name = "Color", Type = "ink-cartridge", Level = 80, Colors = new List<string> { "#00FFFF", "#FF00FF", "#FFFF00" } };

		// Act
		bool isEqual = first == second;

		// Assert
		Assert.True(isEqual);
		Assert.Equal(first.GetHashCode(), second.GetHashCode());
	}

	[Theory]
	[InlineData("Black", "toner", 80, false, "#000000")]
	[InlineData("Color", "ink", 80, false, "#000000")]
	[InlineData("Color", "toner", 79, false, "#000000")]
	[InlineData("Color", "toner", 80, true, "#000000")]
	[InlineData("Color", "toner", 80, false, "#FF00FF")]
	public void GivenTwoSuppliesDifferingInOneValueWhenComparedThenTheyAreNotEqual(string name, string type, int level, bool isReceptacle, string color)
	{
		// Arrange — each case changes one value of the first (provided by InlineData above)
		PrinterSupply first = new PrinterSupply { Name = "Color", Type = "toner", Level = 80, Colors = ["#000000"] };
		PrinterSupply second = new PrinterSupply { Name = name, Type = type, Level = level, IsReceptacle = isReceptacle, Colors = [color] };

		// Act
		bool isEqual = first.Equals(second);

		// Assert
		Assert.False(isEqual);
	}

	[Fact]
	public void GivenASupplyWhenComparedWithNullThenItIsNotEqual()
	{
		// Arrange
		PrinterSupply supply = new PrinterSupply { Name = "Black", Type = "toner" };

		// Act
		bool isEqual = supply.Equals(null);

		// Assert
		Assert.False(isEqual);
	}

	[Fact]
	public void GivenASupplyWithOnlyItsNameAndTypeWhenCreatedThenItsLevelIsUnknownAndItHasNoColours()
	{
		// Arrange
		PrinterSupply supply;

		// Act
		supply = new PrinterSupply { Name = "Black", Type = "toner" };

		// Assert
		Assert.Equal((null, false), (supply.Level, supply.IsReceptacle));
		Assert.Empty(supply.Colors);
	}
}
