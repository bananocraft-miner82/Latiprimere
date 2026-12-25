using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Text encoded in its fonts: characters a font lacks, and control characters, refused with a message that names the
/// character and where it is, or replaced by the style's missing character.
/// </summary>
public sealed class TextShaperTests
{
	[Fact]
	public void GivenACharacterHelveticaLacksWhenShapedThenThrowsArgumentExceptionNamingItAndItsPosition()
	{
		// Arrange — A with a macron, outside Windows-1252
		StyledText text = new StyledText("Caf\u00E9 \u0100", TextStyle.Default.Bold());

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains("U+0100", exception.Message, StringComparison.Ordinal);
		Assert.Contains("position 5", exception.Message, StringComparison.Ordinal);
		Assert.Contains("Helvetica-Bold", exception.Message, StringComparison.Ordinal);
		Assert.Contains("MissingCharacter", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenACharacterOutsideTheBasicPlaneWhenShapedThenTheMessageNamesItWhole()
	{
		// Arrange — a grinning face, a surrogate pair
		StyledText text = new StyledText("Hi \U0001F600", TextStyle.Default);

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains("U+1F600", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("a\tb", "U+0009")]
	[InlineData("a\u0000b", "U+0000")]
	[InlineData("a\u0085b", "U+0085")]
	public void GivenAControlCharacterWhenShapedThenThrowsArgumentException(string value, string code)
	{
		// Arrange (provided by InlineData above)
		StyledText text = new StyledText(value, TextStyle.Default);

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains(code, exception.Message, StringComparison.Ordinal);
		Assert.Contains("control character", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAMissingCharacterWhenShapedThenItStandsInForEachCharacterTheFontLacks()
	{
		// Arrange
		StyledText text = new StyledText("A\u0100\U0001F600\tB", TextStyle.Default.WithMissingCharacter('?'));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert — one stands in for the whole surrogate pair
		Assert.Equal("A???B", string.Concat(shaped.Select(character => character.Character)));
	}

	[Fact]
	public void GivenAMissingCharacterTheFontAlsoLacksWhenShapedThenThrowsArgumentException()
	{
		// Arrange
		StyledText text = new StyledText("A\u0100", TextStyle.Default.WithMissingCharacter('\u0101'));

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains("U+0101", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenGreekInSymbolWhenShapedThenItIsEncodedInSymbolsOwnEncoding()
	{
		// Arrange
		StyledText text = new StyledText("\u03B1\u03B2", TextStyle.Default.WithFamily(FontFamily.Symbol));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert — Symbol shows alpha and beta at a and b
		Assert.Equal([(ushort)'a', (ushort)'b'], shaped.Select(character => character.Code));
	}

	[Fact]
	public void GivenASurrogateWithoutItsOtherHalfWhenShapedThenThrowsArgumentExceptionNamingIt()
	{
		// Arrange — a high surrogate followed by a letter, not a low surrogate (ADR 0089, D6)
		StyledText text = new StyledText("a\uD83Db", TextStyle.Default);

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains("U+D83D", exception.Message, StringComparison.Ordinal);
		Assert.Contains("position 1", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenASurrogateWithoutItsOtherHalfAndAMissingCharacterWhenShapedThenOneStandsInForIt()
	{
		// Arrange — a low surrogate alone, then one at the very end
		StyledText text = new StyledText("a\uDE00b\uD83D", TextStyle.Default.WithMissingCharacter('?'));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert
		Assert.Equal("a?b?", string.Concat(shaped.Select(character => character.Character)));
	}

	[Fact]
	public void GivenASurrogateAsTheMissingCharacterWhenShapedThenThrowsArgumentExceptionNamingIt()
	{
		// Arrange — half a character can't be printed in place of another
		StyledText text = new StyledText("A\u0100", TextStyle.Default.WithMissingCharacter('\uD83D'));

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains("U+D83D", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTextLongerThanTheMessageQuotesWhenRefusedThenItIsShortened()
	{
		// Arrange
		StyledText text = new StyledText(new string('x', 100) + "\u0100", TextStyle.Default);

		// Act
		Action shape = () => TextShaper.Shape([text]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(shape);
		Assert.Contains(new string('x', 39) + "\u2026", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain(new string('x', 41), exception.Message, StringComparison.Ordinal);
	}
}
