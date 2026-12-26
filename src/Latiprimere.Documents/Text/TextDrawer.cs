using Latiprimere.Documents.Fonts;

namespace Latiprimere.Documents.Text;

/// <summary>
/// Draws laid-out text on a PDF page: each line aligned in its width, each fragment in its font and colour, with its
/// kerning, letter spacing, underline and strikethrough (ADR 0078, D4). A standard font's justified text widens its
/// spaces with <c>Tw</c>; an embedded font's with <c>TJ</c>'s adjustments, as <c>Tw</c> doesn't act on its two-byte
/// codes (ADR 0089, D7).
/// </summary>
internal static class TextDrawer
{
	/// <summary>
	/// Draws text.
	/// </summary>
	/// <param name="writer">The PDF writer, with a page started.</param>
	/// <param name="pageHeight">The page's height, in points, to turn positions from the top into PDF's from the
	/// bottom.</param>
	/// <param name="block">The text, laid out for <paramref name="width"/>.</param>
	/// <param name="left">The left of the box it goes in, in points from the page's left.</param>
	/// <param name="top">The top of the box, in points from the page's top.</param>
	/// <param name="width">The box's width, in points, which lines are aligned in.</param>
	/// <param name="alignment">How lines are aligned.</param>
	/// <exception cref="ArgumentNullException"><paramref name="writer"/> or <paramref name="block"/> is
	/// <see langword="null"/>.</exception>
	internal static void Draw(PdfDocumentWriter writer, double pageHeight, TextBlock block, double left, double top, double width, TextAlignment alignment)
	{
		ArgumentNullException.ThrowIfNull(writer);
		ArgumentNullException.ThrowIfNull(block);

		double lineTop = top;

		foreach (TextLine line in block.Lines)
		{
			double spare = Math.Max(0, width - line.Width);
			int spaces = line.SpaceCount;
			bool justify = alignment == TextAlignment.Justify && !line.EndsParagraph && spaces > 0;
			double wordSpacing = justify ? spare / spaces : 0;

			double x = left + alignment switch
			{
				TextAlignment.Center => spare / 2,
				TextAlignment.Right  => spare,
				_                    => 0,
			};

			double baseline = pageHeight - (lineTop + line.Baseline);

			foreach (TextFragment fragment in line.Fragments)
			{
				double fragmentWidth = fragment.Width + (fragment.SpaceCount * wordSpacing);
				TextDrawer.DrawFragment(writer, fragment, x, baseline, wordSpacing, fragmentWidth);
				x += fragmentWidth;
			}

			lineTop += line.Height;
		}
	}

	/// <summary>
	/// Draws one fragment, and its lines.
	/// </summary>
	/// <param name="writer">The PDF writer.</param>
	/// <param name="fragment">The fragment.</param>
	/// <param name="x">Its left, in PDF's points.</param>
	/// <param name="baseline">Its baseline, in PDF's points from the bottom.</param>
	/// <param name="wordSpacing">The space added to each space, in points.</param>
	/// <param name="width">Its width as drawn, word spacing included.</param>
	private static void DrawFragment(PdfDocumentWriter writer, TextFragment fragment, double x, double baseline, double wordSpacing, double width)
	{
		TextStyle style = fragment.Style;
		double red = style.Color.Red / 255.0;
		double green = style.Color.Green / 255.0;
		double blue = style.Color.Blue / 255.0;

		writer.SaveState();
		writer.SetFillColor(red, green, blue);

		switch (fragment.Font)
		{
			case StandardFontMetrics standard:
				writer.DrawText(standard.Font, style.Size, x, baseline, TextDrawer.ToSegments(fragment), style.LetterSpacing.Points, wordSpacing);
				break;

			case IPdfEmbeddedFont embedded:
				writer.DrawText(embedded, style.Size, x, baseline, TextDrawer.ToGlyphs(fragment), style.LetterSpacing.Points, wordSpacing);
				break;

			case MadeFace made:
				// Bold strokes the outline in the text's colour as well as filling it, and moves each glyph on by the
				// stroke's width, as its advance in the layout does; italic slants it (ADR 0089, D8)
				double stroke = made.IsBold ? style.Size * MadeFace.BoldStroke : 0;

				if (made.IsBold)
				{
					writer.SetStrokeColor(red, green, blue);
					writer.SetLineWidth(stroke);
				}

				writer.DrawText(made.Font, style.Size, x, baseline, TextDrawer.ToGlyphs(fragment), style.LetterSpacing.Points + stroke, wordSpacing, made.Slant, made.IsBold);
				break;

			default:
				throw new NotSupportedException();
		}

		// Underline and strikethrough as filled rectangles in the text's colour, at the font's own position and
		// thickness; strikethrough through the middle of its lower-case letters
		double thickness = fragment.Font.UnderlineThickness * style.Size / 1000;

		if (style.IsUnderlined)
		{
			double centre = baseline + (fragment.Font.UnderlinePosition * style.Size / 1000);
			writer.AppendRectangle(x, centre - (thickness / 2), width, thickness);
			writer.FillPath();
		}

		if (style.IsStrikethrough)
		{
			double centre = baseline + (fragment.Font.XHeight * style.Size / 2000);
			writer.AppendRectangle(x, centre - (thickness / 2), width, thickness);
			writer.FillPath();
		}

		writer.RestoreState();
	}

	/// <summary>
	/// Turns a fragment in an embedded font into its glyphs, its codes being glyph indexes, each with the kerning
	/// after it.
	/// </summary>
	/// <param name="fragment">The fragment.</param>
	/// <returns>The glyphs.</returns>
	private static List<PdfGlyph> ToGlyphs(TextFragment fragment)
	{
		List<PdfGlyph> glyphs = new List<PdfGlyph>(fragment.Codes.Count);

		for (int index = 0; index < fragment.Codes.Count; index++)
		{
			double kerning = index + 1 < fragment.Codes.Count ? fragment.KerningUnits[index + 1] : 0;

			// TJ's numbers move left, so kerning that brings glyphs closer is positive there (9.4.3)
			glyphs.Add(new PdfGlyph(fragment.Codes[index], fragment.Characters[index].Value, -kerning));
		}

		return glyphs;
	}

	/// <summary>
	/// Splits a fragment's codes into the pieces of a <c>TJ</c> array, at each kerned pair.
	/// </summary>
	/// <param name="fragment">The fragment, in a font whose codes are bytes.</param>
	/// <returns>The pieces.</returns>
	private static List<PdfTextSegment> ToSegments(TextFragment fragment)
	{
		List<PdfTextSegment> segments = new List<PdfTextSegment>();
		int start = 0;

		for (int index = 1; index <= fragment.Codes.Count; index++)
		{
			double kerning = index < fragment.Codes.Count ? fragment.KerningUnits[index] : 0;

			if (index == fragment.Codes.Count || kerning != 0)
			{
				byte[] bytes = new byte[index - start];

				for (int code = start; code < index; code++)
				{
					bytes[code - start] = (byte)fragment.Codes[code];
				}

				// TJ's numbers move left, so kerning that brings characters closer is positive there (9.4.3)
				segments.Add(new PdfTextSegment(bytes, -kerning));
				start = index;
			}
		}

		return segments;
	}
}
