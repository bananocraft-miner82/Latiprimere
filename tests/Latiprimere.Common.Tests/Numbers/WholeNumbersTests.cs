using System.Globalization;
using Xunit;

namespace Latiprimere.Common.Tests.Numbers;

public sealed class WholeNumbersTests
{
	[Theory]
	[InlineData("12", 12, 12)]
	[InlineData("-3", -3, null)]
	[InlineData("+3", 3, null)]
	[InlineData(null, null, null)]
	[InlineData("", null, null)]
	[InlineData(" 1", null, null)]
	[InlineData("1.5", null, null)]
	[InlineData("1,000", null, null)]
	[InlineData("99999999999", null, null)]
	public void GivenTextWhenReadThenOnlyAWholeNumberIsGiven(string? text, int? expected, int? expectedDigits)
	{
		// Arrange — the text, the number, and the number where only digits are read

		// Act
		int? number = WholeNumbers.Read<int>(text);
		int? digits = WholeNumbers.ReadDigits<int>(text);

		// Assert
		Assert.Equal(expected, number);
		Assert.Equal(expectedDigits, digits);
	}

	[Fact]
	public void GivenACultureWithItsOwnMinusSignWhenReadThenTheProtocolsIsRead()
	{
		// Arrange — Swedish writes a longer minus sign
		CultureInfo before = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("sv-SE") { NumberFormat = { NegativeSign = "\u2212" } };

		try
		{
			// Act
			long? number = WholeNumbers.Read<long>("-3");

			// Assert
			Assert.Equal(-3, number);
		}
		finally
		{
			CultureInfo.CurrentCulture = before;
		}
	}

	[Theory]
	[InlineData("1", 1L, 9L, true)]
	[InlineData("9", 1L, 9L, true)]
	[InlineData("0", 1L, 9L, false)]
	[InlineData("10", 1L, 9L, false)]
	[InlineData("2.5", 1L, 9L, false)]
	[InlineData("-5", null, 9L, true)]
	[InlineData("9223372036854775807", null, null, true)]
	[InlineData("9223372036854775808", null, null, false)]
	public void GivenLimitsWhenANumberIsCheckedThenOnlyAWholeOneInsideIsFine(string number, long? min, long? max, bool expected)
	{
		// Arrange
		decimal value = decimal.Parse(number, CultureInfo.InvariantCulture);

		// Act
		bool isWithin = WholeNumbers.IsWithin(value, min, max);

		// Assert
		Assert.Equal(expected, isWithin);
	}
}
