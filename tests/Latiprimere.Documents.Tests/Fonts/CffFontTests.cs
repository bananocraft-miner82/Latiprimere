using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// CFF tables read (ADR 0089, D1): name-keyed and CID-keyed fonts, their font dictionaries and subroutines, each
/// glyph's charstring run to check it and find its bounds, and charstrings that can't be drawn refused (D12).
/// </summary>
public sealed class CffFontTests
{
	[Theory]
	[InlineData(false, false)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public void GivenACffFontWhenItsGlyphsAreRunThenEachHasItsRectanglesBounds(bool isCidKeyed, bool usesSubroutines)
	{
		// Arrange
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Cff.IsCidKeyed = isCidKeyed;
		builder.Cff.UsesSubroutines = usesSubroutines;
		builder.Add('A', 600, top: 700);
		builder.Add('B', 640, top: 650);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");
		ushort a = font.GetGlyph(new Rune('A'));
		ushort b = font.GetGlyph(new Rune('B'));

		// Assert
		Assert.Equal(isCidKeyed, font.Cff!.IsCidKeyed);
		Assert.Equal(isCidKeyed ? 2 : 1, font.Cff.FontDictionaries.Count);
		Assert.Equal((0, 0, 600, 700), font.Cff.GetBounds(a));
		Assert.Equal((0, 0, 640, 650), font.Cff.GetBounds(b));
		Assert.Equal(isCidKeyed ? b % 2 : 0, font.Cff.GetFontDictionary(b));
	}

	[Fact]
	public void GivenFontSelectFormat3WhenReadThenEachGlyphHasItsRangesDictionary()
	{
		// Arrange — glyphs 0 to 2 (.notdef, A, B) in the second dictionary, 3 (C) in the first
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Cff.IsCidKeyed = true;
		builder.Cff.FontSelectRanges = ([(0, 1), (3, 0)], 4);
		builder.Add('A', 600, top: 700);
		builder.Add('B', 600, top: 700);
		builder.Add('C', 600, top: 700);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert
		Assert.Equal(1, font.Cff!.GetFontDictionary(font.GetGlyph(new Rune('B'))));
		Assert.Equal(0, font.Cff.GetFontDictionary(font.GetGlyph(new Rune('C'))));
	}

	[Theory]
	[InlineData(new ushort[] { 1, 3 }, 4)]
	[InlineData(new ushort[] { 0, 3, 0, 3 }, 4)]
	[InlineData(new ushort[] { 0, 2, 2 }, 4)]
	[InlineData(new ushort[] { 0, 3 }, 3)]
	public void GivenFontSelectRangesThatDontStartAtZeroAndRiseWhenReadThenTheFontIsRefused(ushort[] firsts, int sentinel)
	{
		// Arrange — out of order, ranges like these could each cover the whole font again
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Cff.IsCidKeyed = true;
		builder.Cff.FontSelectRanges = (firsts.Select(first => (first, (byte)0)).ToList(), (ushort)sentinel);
		builder.Add('A', 600, top: 700);
		builder.Add('B', 600, top: 700);
		builder.Add('C', 600, top: 700);

		// Act
		void read()
		{
			_ = OpenTypeFont.Read(builder.Build(), 0, "test.otf");
		}

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("CFF", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenACffFontWithoutOs2HeightsWhenReadThenTheyAreTheTopsOfHAndX()
	{
		// Arrange — OS/2 version 1 hasn't cap and x-heights
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Os2Version = 1;
		builder.Add('H', 600, top: 720);
		builder.Add('x', 500, top: 480);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert
		Assert.Equal(720, font.CapHeight, 6);
		Assert.Equal(480, font.XHeight, 6);
	}

	[Fact]
	public void GivenAnEmptyGlyphWhenRunThenItIsUsableWithoutBounds()
	{
		// Arrange
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Add(' ', 250, top: null);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");
		bool encoded = font.TryEncode(new Rune(' '), out ushort code);

		// Assert
		Assert.True(encoded);
		Assert.True(font.Cff!.IsUsable(code));
		Assert.Null(font.Cff.GetBounds(code));
	}

	[Theory]
	[MemberData(nameof(CffFontTests.Unusable))]
	public void GivenACharStringThatCannotBeDrawnWhenEncodedThenItsCharacterIsMissing(string what)
	{
		// Arrange
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Add('A', 600, top: 700);
		builder.Add('B', 600, top: 700);
		builder.Cff.CharStrings[2] = CffFontTests.CreateUnusable(what, builder.Cff);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert — the font is read, and A still drawn; B can't be, so is shown as missing
		Assert.True(font.TryEncode(new Rune('A'), out _), what);
		Assert.False(font.TryEncode(new Rune('B'), out ushort code), what);
		Assert.Equal(0, code);
	}

	[Fact]
	public void GivenHintsAndAHintMaskWhenRunThenTheMasksBytesAreSkipped()
	{
		// Arrange — nine stems: two from hstemhm, then seven vstems before hintmask, so its mask is two bytes, the
		// second 0x15, which as an operator would be rmoveto with too few operands
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Add('A', 600, top: 700);
		byte[] hints = TestCffBuilder.Code(0, 10, 100, 10, "hstemhm", 0, 10, 20, 10, 40, 10, 60, 10, 80, 10, 100, 10, 120, 10);
		byte[] drawing = TestCffBuilder.Code(0, 0, "rmoveto", 600, 0, "rlineto", 0, 700, "rlineto", "endchar");
		builder.Cff.CharStrings[1] = [.. hints, 19, 0xFF, 0x15, .. drawing];

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert
		Assert.Equal((0, 0, 600, 700), font.Cff!.GetBounds(font.GetGlyph(new Rune('A'))));
	}

	[Fact]
	public void GivenAWidthBeforeTheFirstMoveWhenRunThenItIsNotAPoint()
	{
		// Arrange — 600 is the width; the move is to (10, 20)
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Add('A', 600, top: 700);
		builder.Cff.CharStrings[1] = TestCffBuilder.Code(600, 10, 20, "rmoveto", 100, 0, "rlineto", "endchar");

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert
		Assert.Equal((10, 20, 110, 20), font.Cff!.GetBounds(font.GetGlyph(new Rune('A'))));
	}

	[Fact]
	public void GivenArithmeticWhenRunThenItsResultsAreTheOperands()
	{
		// Arrange — (50 + 25) and (300 - 100) / 2
		TestFontBuilder builder = CffFontTests.CreateBuilder();
		builder.Add('A', 600, top: 700);
		builder.Cff.CharStrings[1] = TestCffBuilder.Code(0, 0, "rmoveto", 50, 25, "add", 300, 100, "sub", 2, "div", "rlineto", "endchar");

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert
		Assert.Equal((0, 0, 75, 100), font.Cff!.GetBounds(font.GetGlyph(new Rune('A'))));
	}

	[Fact]
	public void GivenNotoSansScWhenEveryGlyphIsRunThenEachCanBeDrawnWithinTheFontsBox()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSansSC;

		// Act and Assert — the subset's every glyph, through its seven font dictionaries and their subroutines
		Assert.True(font.Cff!.IsCidKeyed);
		Assert.Equal(7, font.Cff.FontDictionaries.Count);

		for (ushort glyph = 0; glyph < font.GlyphCount; glyph++)
		{
			Assert.True(font.Cff.IsUsable(glyph), $"glyph {glyph}");

			if (font.Cff.GetBounds(glyph) is { } bounds)
			{
				Assert.InRange(bounds.XMin, -1100, 2100);
				Assert.InRange(bounds.YMax, -1100, 2100);
			}
		}

		Assert.Equal(733, font.CapHeight, 6);
	}

	/// <summary>
	/// Gets the kinds of charstring that can't be drawn.
	/// </summary>
	/// <returns>Each kind's name.</returns>
	public static TheoryData<string> Unusable()
	{
		return new TheoryData<string>(
			"stack overflow",
			"subroutines too deep",
			"subroutines run too many times",
			"missing subroutine",
			"return outside a subroutine",
			"too few operands",
			"seac",
			"random",
			"reserved operator",
			"blend",
			"division by zero",
			"cut short");
	}

	/// <summary>
	/// Makes a charstring of a kind that can't be drawn.
	/// </summary>
	/// <param name="what">The kind.</param>
	/// <param name="cff">The font's CFF builder, given global subroutines the charstring calls.</param>
	/// <returns>The charstring.</returns>
	private static byte[] CreateUnusable(string what, TestCffBuilder cff)
	{
		// Global subroutines are numbered as stored less the bias, 107: the builder's own is 0, and these from 1
		switch (what)
		{
			case "stack overflow":
				return [.. Enumerable.Repeat((byte)139, 49), 14];

			case "subroutines too deep":
				// Each calls the next: eleven deep, past the ten allowed
				for (int level = 1; level <= 11; level++)
				{
					cff.ExtraGlobalSubroutines.Add(level < 11 ? TestCffBuilder.Code(level + 1 - 107, "callgsubr", "return") : TestCffBuilder.Code("return"));
				}

				return TestCffBuilder.Code(1 - 107, "callgsubr", "endchar");

			case "subroutines run too many times":
				// Nine levels, each calling the next four times: never deeper than allowed, but 4^9 calls, far past the
				// steps allowed
				for (int level = 1; level <= 9; level++)
				{
					cff.ExtraGlobalSubroutines.Add(level < 9 ? TestCffBuilder.Code([.. Enumerable.Repeat<object[]>([level + 1 - 107, "callgsubr"], 4).SelectMany(call => call), "return"]) : TestCffBuilder.Code("return"));
				}

				return TestCffBuilder.Code(1 - 107, "callgsubr", "endchar");

			case "missing subroutine":
				return TestCffBuilder.Code(50, "callgsubr", "endchar");

			case "return outside a subroutine":
				return TestCffBuilder.Code("return");

			case "too few operands":
				return TestCffBuilder.Code(0, 0, "rmoveto", 10, "rlineto", "endchar");

			case "seac":
				return TestCffBuilder.Code(0, 0, 65, 66, "endchar");

			case "random":
				return TestCffBuilder.Code(0, 0, "rmoveto", "random", 0, "rlineto", "endchar");

			case "reserved operator":
				return TestCffBuilder.Code(0, 0, "rmoveto", "reserved", "endchar");

			case "blend":
				return TestCffBuilder.Code(0, 0, "rmoveto", 0, 1, "blend", "endchar");

			case "division by zero":
				return TestCffBuilder.Code(0, 0, "rmoveto", 10, 0, "div", 0, "rlineto", "endchar");

			default:
				// A three-byte number missing its last byte
				return [28, 0];
		}
	}

	/// <summary>
	/// Makes a builder of a CFF font with OS/2's version 4.
	/// </summary>
	/// <returns>The builder.</returns>
	private static TestFontBuilder CreateBuilder()
	{
		return new TestFontBuilder { OutlineKind = TestFontBuilder.Outlines.Cff, Os2Version = 4 };
	}
}
