using Xunit;

namespace Latiprimere.Common.Tests.Checks;

/// <summary>
/// The checks added to .NET's exception types refuse what they're for, as its own <c>ThrowIf</c> methods do, and let
/// everything else through: <c>ThrowIfUndefined</c> a value its enum doesn't define, <c>ThrowIfNotFinite</c> NaN and
/// infinity, <c>ThrowIfAnyNotFinite</c> any of several, <c>ThrowIfNotPositive</c> a size that isn't more than 0 and
/// finite, <c>ThrowIfNotComponent</c> a fraction outside 0 to 1, and <c>ThrowIfControlCharacter</c> text with a
/// control character.
/// </summary>
public sealed class ArgumentExceptionExtensionsTests
{
	/// <summary>
	/// An enum like the options', with a gap in its values.
	/// </summary>
	private enum Shade
	{
		/// <summary>
		/// The first.
		/// </summary>
		Light = 0,

		/// <summary>
		/// The second, after a gap.
		/// </summary>
		Dark = 2,
	}

	/// <summary>
	/// A flags enum, whose combinations it doesn't name are refused.
	/// </summary>
	[Flags]
	private enum Sides
	{
		/// <summary>
		/// Neither.
		/// </summary>
		None = 0,

		/// <summary>
		/// The front.
		/// </summary>
		Front = 1,

		/// <summary>
		/// The back.
		/// </summary>
		Back = 2,
	}

	[Fact]
	public void GivenEveryValueTheEnumDefinesWhenCheckedThenNoneThrows()
	{
		// Arrange
		Shade[] shades = Enum.GetValues<Shade>();

		// Act
		Exception?[] thrown = shades.Select(shade => Record.Exception(() => ArgumentOutOfRangeException.ThrowIfUndefined(shade))).ToArray();

		// Assert
		Assert.All(thrown, Assert.Null);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(3)]
	[InlineData(-1)]
	[InlineData(int.MaxValue)]
	public void GivenAValueTheEnumDoesntDefineWhenCheckedThenThrowsArgumentOutOfRangeExceptionWithIt(int value)
	{
		// Arrange — a gap, a value past the last, and values no cast should produce
		Shade shade = (Shade)value;

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfUndefined(shade, "Setting");

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal("Setting", exception.ParamName);
		Assert.Equal(shade, exception.ActualValue);
	}

	[Fact]
	public void GivenNoNameWhenAValueIsRefusedThenTheExpressionPassedIsNamed()
	{
		// Arrange
		Shade chosen = (Shade)7;

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfUndefined(chosen);

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal(nameof(chosen), exception.ParamName);
	}

	[Fact]
	public void GivenAFlagsCombinationTheEnumDoesntNameWhenCheckedThenThrows()
	{
		// Arrange — Enum.IsDefined names single values, so a check for a flags enum must be written for it
		Sides both = Sides.Front | Sides.Back;

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfUndefined(both);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(check);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(double.Epsilon)]
	[InlineData(double.MaxValue)]
	[InlineData(double.MinValue)]
	public void GivenAFiniteNumberWhenCheckedThenItDoesntThrow(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Exception? thrown = Record.Exception(() => ArgumentOutOfRangeException.ThrowIfNotFinite(value));

		// Assert
		Assert.Null(thrown);
	}

	[Theory]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void GivenANumberThatIsntFiniteWhenCheckedThenThrowsArgumentOutOfRangeExceptionWithIt(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfNotFinite(value, "width");

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal("width", exception.ParamName);
		Assert.Equal(value, exception.ActualValue);
	}

	[Fact]
	public void GivenNoNameWhenANumberIsRefusedThenTheExpressionPassedIsNamed()
	{
		// Arrange
		double spacing = double.NaN;

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfNotFinite(spacing);

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal(nameof(spacing), exception.ParamName);
	}

	[Theory]
	[InlineData("")]
	[InlineData("1234")]
	[InlineData("Caf\u00E9 \u20AC")]
	[InlineData("\uD83D\uDE00")]
	[InlineData("\u00A0\u2028")]
	public void GivenTextWithNoControlCharacterWhenCheckedThenItDoesntThrow(string text)
	{
		// Arrange — accents, the euro sign, an emoji's surrogate pair, a no-break space and a line separator, which
		// aren't control characters

		// Act
		Exception? thrown = Record.Exception(() => ArgumentException.ThrowIfControlCharacter(text, ArgumentExceptionExtensionsTests.Message));

		// Assert
		Assert.Null(thrown);
	}

	[Theory]
	[InlineData("12\u000034", '\u0000')]
	[InlineData("a\tb", '\t')]
	[InlineData("a\rb", '\r')]
	[InlineData("a\nb", '\n')]
	[InlineData("a\u001Bb", '\u001B')]
	[InlineData("a\u007Fb", '\u007F')]
	[InlineData("a\u0085b", '\u0085')]
	[InlineData("a\u009Fb", '\u009F')]
	public void GivenTextWithAControlCharacterWhenCheckedThenThrowsArgumentExceptionWithItsMessage(string text, char control)
	{
		// Arrange — the C0 and C1 controls, DEL among them

		// Act
		Action check = () => ArgumentException.ThrowIfControlCharacter(text, ArgumentExceptionExtensionsTests.Message, paramName: "Account");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(check);
		Assert.Equal("Account", exception.ParamName);
		Assert.StartsWith(ArgumentExceptionExtensionsTests.Message(control), exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenLineFeedsAllowedWhenTextHasOneThenItDoesntThrow()
	{
		// Arrange
		string text = "first\nsecond\n";

		// Act
		Exception? thrown = Record.Exception(() => ArgumentException.ThrowIfControlCharacter(text, ArgumentExceptionExtensionsTests.Message, allowLineFeeds: true));

		// Assert
		Assert.Null(thrown);
	}

	[Theory]
	[InlineData("first\r\nsecond", '\r')]
	[InlineData("first\tsecond\n", '\t')]
	public void GivenLineFeedsAllowedWhenTextHasAnotherControlCharacterThenThrowsNamingIt(string text, char control)
	{
		// Arrange — only a line feed is allowed, so a carriage return is refused unless the caller normalises it first

		// Act
		Action check = () => ArgumentException.ThrowIfControlCharacter(text, ArgumentExceptionExtensionsTests.Message, allowLineFeeds: true);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(check);
		Assert.StartsWith(ArgumentExceptionExtensionsTests.Message(control), exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenNoNameWhenTextIsRefusedThenTheExpressionPassedIsNamed()
	{
		// Arrange
		string pin = "12\t34";

		// Act
		Action check = () => ArgumentException.ThrowIfControlCharacter(pin, ArgumentExceptionExtensionsTests.Message);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(check);
		Assert.Equal(nameof(pin), exception.ParamName);
	}

	[Fact]
	public void GivenTextWithNoControlCharacterWhenCheckedThenTheMessageIsntMade()
	{
		// Arrange — a message may be costly to format, so it's made only for a character refused
		int made = 0;

		// Act
		ArgumentException.ThrowIfControlCharacter("plain text", character => $"{++made}");

		// Assert
		Assert.Equal(0, made);
	}

	[Theory]
	[InlineData(double.Epsilon)]
	[InlineData(0.5)]
	[InlineData(double.MaxValue)]
	public void GivenAPositiveFiniteNumberWhenCheckedForPositiveThenItIsAllowed(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Exception? thrown = Record.Exception(() => ArgumentOutOfRangeException.ThrowIfNotPositive(value));

		// Assert
		Assert.Null(thrown);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(-1.0)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void GivenANumberThatIsntPositiveAndFiniteWhenCheckedForPositiveThenThrowsWithIt(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfNotPositive(value, "width");

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal("width", exception.ParamName);
		Assert.Equal(value, exception.ActualValue);
	}

	[Fact]
	public void GivenAPositiveCheckWithNoNameWhenItThrowsThenItNamesTheArgument()
	{
		// Arrange
		double lineWidth = 0;

		// Act
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfNotPositive(lineWidth));

		// Assert
		Assert.Equal(nameof(lineWidth), exception.ParamName);
	}

	[Theory]
	[InlineData(0.0)]
	[InlineData(0.25)]
	[InlineData(1.0)]
	public void GivenAFractionFrom0To1WhenCheckedAsAComponentThenItIsAllowed(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Exception? thrown = Record.Exception(() => ArgumentOutOfRangeException.ThrowIfNotComponent(value));

		// Assert
		Assert.Null(thrown);
	}

	[Theory]
	[InlineData(-0.001)]
	[InlineData(1.001)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void GivenANumberOutside0To1WhenCheckedAsAComponentThenThrowsWithIt(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfNotComponent(value, "red");

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal("red", exception.ParamName);
		Assert.Equal(value, exception.ActualValue);
	}

	[Fact]
	public void GivenFiniteNumbersWhenCheckedTogetherThenTheyAreAllowed()
	{
		// Arrange
		double[] values = [0, -1.5, double.MaxValue, double.Epsilon];

		// Act
		Exception? thrown = Record.Exception(() => ArgumentOutOfRangeException.ThrowIfAnyNotFinite("x", values));

		// Assert
		Assert.Null(thrown);
	}

	[Fact]
	public void GivenNoNumbersWhenCheckedTogetherThenNothingIsRefused()
	{
		// Act
		Exception? thrown = Record.Exception(() => ArgumentOutOfRangeException.ThrowIfAnyNotFinite("x"));

		// Assert
		Assert.Null(thrown);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(2)]
	[InlineData(3)]
	public void GivenNumbersOfWhichOneIsntFiniteWhenCheckedTogetherThenThrowsWithTheFirstSuch(int position)
	{
		// Arrange — a later NaN too, which isn't the one reported
		double[] values = [1, 2, 3, 4, double.NaN];
		values[position] = double.PositiveInfinity;

		// Act
		Action check = () => ArgumentOutOfRangeException.ThrowIfAnyNotFinite("x", values);

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(check);
		Assert.Equal("x", exception.ParamName);
		Assert.Equal(double.PositiveInfinity, exception.ActualValue);
	}

	/// <summary>
	/// A message naming the character, as ZPL's and ESC/POS's do.
	/// </summary>
	/// <param name="character">The character refused.</param>
	/// <returns>The message.</returns>
	private static string Message(char character)
	{
		return $"U+{(int)character:X4} can't be printed.";
	}
}
