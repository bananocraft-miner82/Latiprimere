using System.Globalization;
using Xunit;

namespace Latiprimere.Common.Tests.Numbers;

/// <summary>
/// <see cref="TypedNumbers"/>: numbers as people type them.
/// </summary>
public sealed class TypedNumbersTests
{
	[Theory]
	[InlineData("12.5", "12.5")]
	[InlineData("12,5", "12.5")]
	[InlineData(" 7 ", "7")]
	[InlineData("-0,25", "-0.25")]
	[InlineData("\u22120,25", "-0.25")]
	[InlineData(",5", "0.5")]
	[InlineData("1.234,5", null)]
	[InlineData("1e3", null)]
	[InlineData("12 mm", null)]
	[InlineData("99999999999999999999999999999999", null)]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void GivenANumberTypedWhenReadThenAPointAndACommaAreAlikeInEveryCulture(string? text, string? expected)
	{
		CultureInfo before = CultureInfo.CurrentCulture;

		try
		{
			foreach (string culture in new[] { "en-GB", "nl-NL" })
			{
				// Arrange
				CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

				// Act
				decimal? number = TypedNumbers.Read(text, CultureInfo.CurrentCulture);

				// Assert
				Assert.Equal(expected, number?.ToString(CultureInfo.InvariantCulture));
			}
		}
		finally
		{
			CultureInfo.CurrentCulture = before;
		}
	}

	[Theory]
	[InlineData("fa-IR")]
	[InlineData("ar-EG")]
	[InlineData("ar-SA")]
	[InlineData("ps-AF")]
	[InlineData("he-IL")]
	[InlineData("ur-PK")]
	[InlineData("sv-SE")]
	[InlineData("nl-NL")]
	[InlineData("de-CH")]
	[InlineData("en-GB")]
	public void GivenANumberWrittenForACultureWhenReadBackThenItIsTheSame(string name)
	{
		// Arrange
		CultureInfo culture = CultureInfo.GetCultureInfo(name);
		decimal[] numbers = [215.9m, -12.5m, -3m, 0m];

		// Act
		decimal?[] read = [.. numbers.Select(number => TypedNumbers.Read(number.ToString("0.##", culture), culture))];

		// Assert — and a point and a comma are still understood
		Assert.Equal(numbers.Select(number => (decimal?)number), read);
		Assert.Equal((12.5m, 12.5m), (TypedNumbers.Read("12.5", culture), TypedNumbers.Read("12,5", culture)));
	}
}
