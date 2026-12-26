
using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// One of PDF's standard 14 fonts: its codes are bytes, in <c>WinAnsiEncoding</c> for all but Symbol and ZapfDingbats,
/// which have encodings of their own, and its widths and kerning are Adobe's, from <see cref="StandardFontData"/>.
/// </summary>
internal sealed class StandardFontMetrics : IDocumentFont
{
	private readonly short[] widths;            // Advance widths, by byte
	private readonly ushort[] kerningPairs;     // Kerned pairs, first byte high, sorted
	private readonly short[] kerningValues;     // Their adjustments, in the same order
	private readonly char[] unicodeCharacters;  // For a font with its own encoding: the characters it shows, sorted
	private readonly byte[] unicodeCodes;       // Their bytes, in the same order

	/// <summary>
	/// Initialises a new instance of the <see cref="StandardFontMetrics"/> class.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="ascender">How far its tallest letters rise.</param>
	/// <param name="descender">How far its descenders fall, negative.</param>
	/// <param name="capHeight">The height of its capitals.</param>
	/// <param name="xHeight">The height of its x.</param>
	/// <param name="underlinePosition">Where its underline's centre lies.</param>
	/// <param name="underlineThickness">Its underline's thickness.</param>
	/// <param name="widths">The advance width of each of the 256 bytes; 0 for a byte that shows nothing.</param>
	/// <param name="kerningPairs">The kerned pairs, the first byte in the high half, sorted.</param>
	/// <param name="kerningValues">Their adjustments.</param>
	/// <param name="unicodeCharacters">For Symbol and ZapfDingbats, the characters they show, sorted; empty
	/// otherwise.</param>
	/// <param name="unicodeCodes">The bytes that show them.</param>
	public StandardFontMetrics
	(
		PdfStandardFont font,
		int             ascender,
		int             descender,
		int             capHeight,
		int             xHeight,
		int             underlinePosition,
		int             underlineThickness,
		short[]         widths,
		ushort[]        kerningPairs,
		short[]         kerningValues,
		char[]          unicodeCharacters,
		byte[]          unicodeCodes
	)
	{
		this.Font = font;
		this.Name = PdfStandardFonts.GetBaseFont(font);
		this.Ascender = ascender;
		this.Descender = descender;
		this.CapHeight = capHeight;
		this.XHeight = xHeight;
		this.UnderlinePosition = underlinePosition;
		this.UnderlineThickness = underlineThickness;
		this.widths = widths;
		this.kerningPairs = kerningPairs;
		this.kerningValues = kerningValues;
		this.unicodeCharacters = unicodeCharacters;
		this.unicodeCodes = unicodeCodes;
	}

	/// <summary>Gets the font, as the PDF writer names it.</summary>
	public PdfStandardFont Font { get; }

	/// <inheritdoc/>
	public string Name { get; }

	/// <inheritdoc/>
	public double Ascender { get; }

	/// <inheritdoc/>
	public double Descender { get; }

	/// <inheritdoc/>
	public double CapHeight { get; }

	/// <inheritdoc/>
	public double XHeight { get; }

	/// <inheritdoc/>
	public double UnderlinePosition { get; }

	/// <inheritdoc/>
	public double UnderlineThickness { get; }

	/// <inheritdoc/>
	public bool TryEncode(Rune character, out ushort code)
	{
		// Every character the standard fonts show is in the Basic Multilingual Plane
		if (!character.IsBmp)
		{
			code = 0;

			return false;
		}

		char value16 = (char)character.Value;

		if (PdfStandardFonts.UsesWinAnsiEncoding(this.Font))
		{
			bool encoded = PdfWinAnsiEncoding.TryEncode(value16, out byte value);
			code = value;

			return encoded;
		}

		int index = Array.BinarySearch(this.unicodeCharacters, value16);
		code = index >= 0 ? this.unicodeCodes[index] : (ushort)0;

		return index >= 0;
	}

	/// <inheritdoc/>
	public double GetAdvance(ushort code)
	{
		return code < this.widths.Length ? this.widths[code] : 0;
	}

	/// <inheritdoc/>
	public double GetKerning(ushort first, ushort second)
	{
		if (first > byte.MaxValue || second > byte.MaxValue)
		{
			return 0;
		}

		int index = Array.BinarySearch(this.kerningPairs, (ushort)((first << 8) | second));

		return index >= 0 ? this.kerningValues[index] : 0;
	}
}
