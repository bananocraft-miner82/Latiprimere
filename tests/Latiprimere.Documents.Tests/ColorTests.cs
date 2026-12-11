using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Colours: from their components, greys, and hexadecimal as web pages write them.
/// </summary>
public sealed class ColorTests
{
	[Theory]
	[InlineData("#1F4E79", 0x1F, 0x4E, 0x79)]
	[InlineData("1f4e79", 0x1F, 0x4E, 0x79)]
	[InlineData("#F80", 0xFF, 0x88, 0x00)]
	[InlineData(" #000 ", 0, 0, 0)]
	public void GivenHexadecimalWhenReadThenItIsTheColour(string hex, int red, int green, int blue)
	{
		// Arrange (provided by InlineData above)

		// Act
		Color color = Color.FromHex(hex);

		// Assert
		Assert.Equal(Color.FromRgb((byte)red, (byte)green, (byte)blue), color);
	}

	[Theory]
	[InlineData("")]
	[InlineData("#")]
	[InlineData("#12345")]
	[InlineData("#GGGGGG")]
	[InlineData("#1234567")]
	[InlineData("red")]
	public void GivenTextThatIsntAColourWhenReadThenThrowsFormatException(string hex)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action read = () => Color.FromHex(hex);

		// Assert
		FormatException exception = Assert.Throws<FormatException>(read);
		Assert.Contains(hex, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenColoursWhenAskedThenGreysAreKnownAndHexadecimalRoundTrips()
	{
		// Arrange
		Color grey = Color.FromGray(128);
		Color blue = Color.FromHex("#1F4E79");

		// Act and Assert
		Assert.True(grey.IsGray);
		Assert.True(Color.Black.IsGray && Color.White.IsGray);
		Assert.False(blue.IsGray);
		Assert.Equal("#1F4E79", blue.ToHex());
		Assert.Equal("#808080", grey.ToString());
		Assert.Equal(blue, Color.FromHex(blue.ToHex()));
	}
}
