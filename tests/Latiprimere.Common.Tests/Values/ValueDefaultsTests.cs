using Xunit;

namespace Latiprimere.Common.Tests.Values;

public sealed class ValueDefaultsTests
{
	[Theory]
	[InlineData(DuplexMode.PrinterDefault, null)]
	[InlineData(DuplexMode.LongEdge, DuplexMode.LongEdge)]
	public void GivenAValueWhenItIsItsTypesDefaultThenThereIsNone(DuplexMode value, DuplexMode? expected)
	{
		// Arrange (provided by InlineData above)

		// Act
		DuplexMode? given = ValueDefaults.NullIfDefault(value);

		// Assert
		Assert.Equal(expected, given);
	}

	[Theory]
	[InlineData(DuplexMode.LongEdge, DuplexMode.LongEdge)]
	[InlineData(null, DuplexMode.ShortEdge)]
	[InlineData("LongEdge", DuplexMode.ShortEdge)]
	public void GivenAnObjectWhenItIsNotOfTheKindThenTheFallbackIsGiven(object? value, DuplexMode expected)
	{
		// Arrange (provided by InlineData above)

		// Act
		DuplexMode given = ValueDefaults.GetValueOr(value, DuplexMode.ShortEdge);

		// Assert
		Assert.Equal(expected, given);
	}
}
