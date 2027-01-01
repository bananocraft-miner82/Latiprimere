using Xunit;

namespace Latiprimere.Common.Tests.FileNames;

public sealed class SafeFileNameTests
{
	[Theory]
	[InlineData("Invoice 1042", "Invoice 1042")]
	[InlineData("Résumé – été 日本", "Résumé – été 日本")]
	[InlineData("report.docx", "report.docx")]
	[InlineData("C:\\Users\\me/a.txt", "C--Users-me-a.txt")]
	[InlineData("What? \"This\" <1|2> *", "What- -This- -1-2- -")]
	[InlineData("one\ttwo\nthree", "one-two-three")]
	[InlineData("  spaced out. . ", "spaced out")]
	[InlineData("..\\..\\hidden", "-..-hidden")]
	[InlineData(".hidden", "hidden")]
	[InlineData("con", "_con")]
	[InlineData("LPT1.old.txt", "_LPT1.old.txt")]
	[InlineData("Contract", "Contract")]
	public void GivenANameWhenMadeAFileNameThenOnlyWhatAFileCannotHaveIsReplaced(string name, string expected)
	{
		// Arrange (provided by InlineData above)

		// Act
		string made = SafeFileName.Make(name, "Document");

		// Assert
		Assert.Equal(expected, made);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("...")]
	[InlineData("???")]
	[InlineData("/ . /")]
	public void GivenANameWithNothingToUseWhenMadeAFileNameThenTheFallbackIsGiven(string? name)
	{
		// Arrange (provided by InlineData above)

		// Act
		string made = SafeFileName.Make(name, "Document");

		// Assert
		Assert.Equal("Document", made);
	}

	[Theory]
	[InlineData("請", 80)]
	[InlineData("é", 120)]
	[InlineData("\U0001F4C4", 60)]
	public void GivenALongNameWhenMadeAFileNameThenLinuxCanHoldItWithAnExtension(string letter, int expected)
	{
		// Arrange
		string name = string.Concat(Enumerable.Repeat(letter, 200));

		// Act
		string made = SafeFileName.Make(name, "Document");

		// Assert
		Assert.Equal(string.Concat(Enumerable.Repeat(letter, expected)), made);
		Assert.True(System.Text.Encoding.UTF8.GetByteCount(made) <= SafeFileName.MaxBytes);
	}

	[Fact]
	public void GivenALongNameWhenMadeAFileNameThenItIsCutBetweenLetters()
	{
		// Arrange — the emoji is two characters, of which only the first would fit
		string start = new string('a', SafeFileName.MaxLength - 1);

		// Act
		string made = SafeFileName.Make($"{start}\U0001F4C4b", "Document");

		// Assert
		Assert.Equal(start, made);
	}
}
