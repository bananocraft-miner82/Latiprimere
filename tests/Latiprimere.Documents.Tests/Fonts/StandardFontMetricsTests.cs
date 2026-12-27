using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// The standard 14 fonts' metrics, as generated from Adobe's AFM files: widths and kerning by the byte that shows each
/// character, and the faces each style picks. Expected values are read from the AFM files themselves.
/// </summary>
public sealed class StandardFontMetricsTests
{
	[Theory]
	[InlineData('A', 667)]
	[InlineData('H', 722)]
	[InlineData('W', 944)]
	[InlineData(' ', 278)]
	[InlineData('-', 333)]
	[InlineData('\u20AC', 556)]
	[InlineData('\u00A0', 278)]
	[InlineData('\u00AD', 333)]
	public void GivenAHelveticaCharacterWhenMeasuredThenItsWidthIsAdobes(char character, int width)
	{
		// Arrange — no-break space and soft hyphen are shown with the space and hyphen glyphs (annex D)
		StandardFontMetrics font = StandardFontData.Helvetica;

		// Act
		bool encoded = font.TryEncode(new Rune(character), out ushort code);

		// Assert
		Assert.True(encoded);
		Assert.Equal(width, font.GetAdvance(code));
	}

	[Theory]
	[InlineData("Helvetica", 'A', 'V', -70)]
	[InlineData("Helvetica", 'V', 'A', -80)]
	[InlineData("Helvetica", 'T', 'o', -120)]
	[InlineData("Times-Roman", 'A', 'V', -135)]
	[InlineData("Helvetica", 'H', 'H', 0)]
	[InlineData("Courier", 'A', 'V', 0)]
	public void GivenAPairWhenKernedThenTheAdjustmentIsAdobes(string fontName, char first, char second, int kerning)
	{
		// Arrange (provided by InlineData above)
		StandardFontMetrics font = StandardFontMetricsTests.FindFont(fontName);
		Assert.True(font.TryEncode(new Rune(first), out ushort firstCode));
		Assert.True(font.TryEncode(new Rune(second), out ushort secondCode));

		// Act
		double adjustment = font.GetKerning(firstCode, secondCode);

		// Assert
		Assert.Equal(kerning, adjustment);
	}

	[Fact]
	public void GivenCourierWhenMeasuredThenEveryCharacterIsTheSameWidth()
	{
		// Arrange
		StandardFontMetrics font = StandardFontData.CourierBoldOblique;

		// Act
		List<double> widths = Enumerable.Range(0x20, 0xFF - 0x20).Select(value => (char)value)
			.Where(character => font.TryEncode(new Rune(character), out _))
			.Select(character => { font.TryEncode(new Rune(character), out ushort code); return font.GetAdvance(code); })
			.Distinct().ToList();

		// Assert
		Assert.Equal([600.0], widths);
	}

	[Fact]
	public void GivenEveryCharacterWinAnsiEncodingHasWhenMeasuredInEachTextFontThenNoneIsZeroWide()
	{
		// Arrange — the 12 text fonts, and every character PdfWinAnsiEncoding encodes
		IDocumentFont[] fonts =
		[
			StandardFontData.Courier, StandardFontData.CourierBold, StandardFontData.CourierOblique, StandardFontData.CourierBoldOblique,
			StandardFontData.Helvetica, StandardFontData.HelveticaBold, StandardFontData.HelveticaOblique, StandardFontData.HelveticaBoldOblique,
			StandardFontData.TimesRoman, StandardFontData.TimesBold, StandardFontData.TimesItalic, StandardFontData.TimesBoldItalic,
		];
		List<char> characters = Enumerable.Range(0, 0x10000).Select(value => (char)value).Where(character => PdfWinAnsiEncoding.TryEncode(character, out _)).ToList();

		// Act and Assert — 218 of them: printable ASCII, Latin-1 from no-break space, and the 27 Windows-1252 adds
		Assert.Equal(95 + 96 + 27, characters.Count);
		Assert.All(fonts, font => Assert.All(characters, character =>
		{
			Assert.True(font.TryEncode(new Rune(character), out ushort code));
			Assert.True(font.GetAdvance(code) > 0, $"{font.Name} has no width for U+{(int)character:X4}");
		}));
	}

	[Theory]
	[InlineData("Symbol", '\u03B1', 97, 631)]
	[InlineData("Symbol", '\u2192', 174, 987)]
	[InlineData("ZapfDingbats", '\u2714', 52, 846)]
	[InlineData("ZapfDingbats", '\u261E', 43, 939)]
	public void GivenAUnicodeCharacterWhenEncodedInAFontWithItsOwnEncodingThenItsByteAndWidthAreAdobes(string fontName, char character, int expectedCode, int width)
	{
		// Arrange (provided by InlineData above)
		StandardFontMetrics font = StandardFontMetricsTests.FindFont(fontName);

		// Act
		bool encoded = font.TryEncode(new Rune(character), out ushort code);

		// Assert
		Assert.True(encoded);
		Assert.Equal(expectedCode, code);
		Assert.Equal(width, font.GetAdvance(code));
	}

	[Theory]
	[InlineData("Helvetica", '\u0100')]
	[InlineData("Helvetica", '\u03B1')]
	[InlineData("Symbol", '\u0100')]
	[InlineData("ZapfDingbats", 'A')]
	public void GivenACharacterTheFontLacksWhenEncodedThenItIsnt(string fontName, char character)
	{
		// Arrange (provided by InlineData above)
		StandardFontMetrics font = StandardFontMetricsTests.FindFont(fontName);

		// Act
		bool encoded = font.TryEncode(new Rune(character), out _);

		// Assert
		Assert.False(encoded);
	}

	[Theory]
	[InlineData("Helvetica", false, false, "Helvetica")]
	[InlineData("Helvetica", true, false, "HelveticaBold")]
	[InlineData("Helvetica", false, true, "HelveticaOblique")]
	[InlineData("Helvetica", true, true, "HelveticaBoldOblique")]
	[InlineData("Times", false, false, "TimesRoman")]
	[InlineData("Times", true, true, "TimesBoldItalic")]
	[InlineData("Courier", true, false, "CourierBold")]
	[InlineData("Symbol", true, true, "Symbol")]
	[InlineData("ZapfDingbats", true, false, "ZapfDingbats")]
	public void GivenAStyleWhenItsFontIsFoundThenItIsTheFamilysFaceForBoldAndItalic(string family, bool bold, bool italic, string expected)
	{
		// Arrange (provided by InlineData above)
		FontFamily[] families = [FontFamily.Helvetica, FontFamily.Times, FontFamily.Courier, FontFamily.Symbol, FontFamily.ZapfDingbats];
		TextStyle style = TextStyle.Default with { Family = families.Single(candidate => candidate.Name == family), IsBold = bold, IsItalic = italic };

		// Act
		IDocumentFont font = DocumentFonts.Resolve(style);

		// Assert
		Assert.Equal(expected, Assert.IsType<StandardFontMetrics>(font).Font.ToString());
	}

	[Fact]
	public void GivenHelveticaWhenItsVerticalMetricsAreReadThenTheyAreAdobes()
	{
		// Arrange
		StandardFontMetrics font = StandardFontData.Helvetica;

		// Act and Assert
		Assert.Equal(718, font.Ascender);
		Assert.Equal(-207, font.Descender);
		Assert.Equal(718, font.CapHeight);
		Assert.Equal(523, font.XHeight);
		Assert.Equal(-100, font.UnderlinePosition);
		Assert.Equal(50, font.UnderlineThickness);
	}

	/// <summary>
	/// Finds a font by its PostScript name.
	/// </summary>
	/// <param name="name">The name, such as <c>Times-Roman</c>.</param>
	/// <returns>The font.</returns>
	private static StandardFontMetrics FindFont(string name)
	{
		return name switch
		{
			"Helvetica"    => StandardFontData.Helvetica,
			"Times-Roman"  => StandardFontData.TimesRoman,
			"Courier"      => StandardFontData.Courier,
			"Symbol"       => StandardFontData.Symbol,
			"ZapfDingbats" => StandardFontData.ZapfDingbats,
			_              => throw new ArgumentOutOfRangeException(nameof(name), name, null),
		};
	}
}
