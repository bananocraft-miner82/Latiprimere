using System.Globalization;
using System.Text;

namespace Latiprimere;

/// <summary>
/// Writes a PDF document page by page: images, text in the standard 14 fonts or in embedded TrueType and OpenType
/// fonts (ADR 0089, D3), and paths, filled, stroked or clipping, placed on each page (ADR 0045). For PCLm, whose pages are images in strips; for images and text sent as PDF to
/// printers and the Windows spooler that can't take them (Phase 4 plan, P4-1); for the test page (ADR 0059); and,
/// compiled from the same source, for <c>Latiprimere.Documents</c>'s documents (ADR 0078, D10).
/// </summary>
/// <remarks>
/// <para>
/// Each image is written as soon as it is drawn and each page as soon as it ends, so neither has to be held whole;
/// only the page tree waits for the end. Positions and sizes are in points, a 1/72 of an inch, from the page's bottom
/// left corner, as PDF has them.
/// </para>
/// <para>
/// Not safe to use from several threads at once.
/// </para>
/// </remarks>
internal sealed class PdfDocumentWriter : IDisposable
{
	private readonly PdfObjectWriter objects;                         // The file's objects
	private readonly int catalogNumber;                               // The document catalog
	private readonly int pagesNumber;                                 // The page tree, written at the end
	private readonly List<int> pageNumbers = new List<int>();         // Each page, in order
	private readonly List<PdfFontResource> fonts = new List<PdfFontResource>(); // Each font used, in the order first used
	private PdfPageContent? page;                                     // The page being written, between BeginPage and EndPage
	private int pageRotation;                                         // Backs PageRotation

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfDocumentWriter"/> class, and writes the file's header.
	/// </summary>
	/// <param name="output">Where the document goes. It isn't disposed with the writer.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	public PdfDocumentWriter(Stream output)
		: this(output, Array.Empty<string>())
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfDocumentWriter"/> class with comments after the version line,
	/// such as PCLm's <c>PCLm 1.0</c>, and writes the file's header.
	/// </summary>
	/// <param name="output">Where the document goes. It isn't disposed with the writer.</param>
	/// <param name="headerComments">The comments, without their <c>%</c>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> or <paramref name="headerComments"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A comment has a line break, or a character outside ASCII.</exception>
	public PdfDocumentWriter(Stream output, IReadOnlyList<string> headerComments)
	{
		this.objects = new PdfObjectWriter(output, headerComments);
		this.catalogNumber = this.objects.ReserveObject();
		this.pagesNumber = this.objects.ReserveObject();
	}

	/// <summary>
	/// Gets how many pages have been ended.
	/// </summary>
	public int PageCount
	{
		get
		{
			return this.pageNumbers.Count;
		}
	}

	/// <summary>
	/// Gets or sets how far the pages ended from now are turned clockwise as they are shown and printed, in degrees: 0,
	/// 90, 180 or 270, written as each page's <c>/Rotate</c>. 0 by default.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't one of those.</exception>
	public int PageRotation
	{
		get
		{
			return this.pageRotation;
		}

		set
		{
			if (value is not (0 or 90 or 180 or 270))
			{
				throw new ArgumentOutOfRangeException(nameof(value), value, null);
			}

			this.pageRotation = value;
		}
	}

	/// <summary>
	/// Gets or sets the document's title, written in its information dictionary, or <see langword="null"/> for none.
	/// </summary>
	public string? Title { get; set; }

	/// <summary>
	/// Gets or sets who wrote the document, or <see langword="null"/>.
	/// </summary>
	public string? Author { get; set; }

	/// <summary>
	/// Gets or sets what the document is about, or <see langword="null"/>.
	/// </summary>
	public string? Subject { get; set; }

	/// <summary>
	/// Gets or sets the application that made the document's content, or <see langword="null"/>. Latiprimere is
	/// always named as its producer.
	/// </summary>
	public string? Creator { get; set; }

	/// <summary>
	/// Starts a page.
	/// </summary>
	/// <param name="widthPoints">Its width in points.</param>
	/// <param name="heightPoints">Its height in points.</param>
	/// <exception cref="ArgumentOutOfRangeException">A size isn't positive, or isn't finite.</exception>
	/// <exception cref="InvalidOperationException">A page is started already.</exception>
	public void BeginPage(double widthPoints, double heightPoints)
	{
		ArgumentOutOfRangeException.ThrowIfNotPositive(widthPoints);
		ArgumentOutOfRangeException.ThrowIfNotPositive(heightPoints);

		if (this.page is not null)
		{
			throw new InvalidOperationException(PdfMessages.PdfPageAlreadyStarted);
		}

		this.page = new PdfPageContent(widthPoints, heightPoints);
	}

	/// <summary>
	/// Draws an image on the page, stretched to fill a rectangle, and writes its samples to the file now.
	/// </summary>
	/// <param name="image">The image.</param>
	/// <param name="x">The rectangle's left, in points.</param>
	/// <param name="y">Its bottom, in points.</param>
	/// <param name="width">Its width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <exception cref="ArgumentException">The image names a filter as well as asking the writer to compress it, or
	/// its size or bits aren't ones PDF allows.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void DrawImage(PdfImage image, double x, double y, double width, double height)
	{
		this.DrawImage(image, new PdfMatrix(width, 0, 0, height, x, y));
	}

	/// <summary>
	/// Draws an image on the page through a transformation of the unit square it fills, so it can be turned or
	/// mirrored as well as placed, and writes its samples to the file now.
	/// </summary>
	/// <param name="image">The image.</param>
	/// <param name="matrix">Maps the unit square, whose top edge is the image's first row, to the page, in points.</param>
	/// <exception cref="ArgumentException">The image names a filter as well as asking the writer to compress it, or
	/// its size or bits aren't ones PDF allows.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void DrawImage(PdfImage image, PdfMatrix matrix)
	{
		ArgumentNullException.ThrowIfNull(image);

		this.RequirePageOutsidePath();
		this.DrawImage(this.AddImage(image), matrix);
	}

	/// <summary>
	/// Writes an image's samples to the file now, as an object any page may then draw, so an image drawn on many
	/// pages is in the file once (ADR 0078, D7).
	/// </summary>
	/// <param name="image">The image.</param>
	/// <returns>The image's object, to draw with <see cref="DrawImage(PdfImageObject, PdfMatrix)"/>.</returns>
	/// <exception cref="ArgumentException">The image names a filter as well as asking the writer to compress it, or
	/// its size or bits aren't ones PDF allows.</exception>
	/// <exception cref="InvalidOperationException">The file is finished.</exception>
	public PdfImageObject AddImage(PdfImage image)
	{
		ArgumentNullException.ThrowIfNull(image);

		if ((image.Filter is not null && image.Encoding != PdfStreamEncoding.None)
			|| image.Width < 1 || image.Height < 1
			|| image.BitsPerComponent is not (1 or 2 or 4 or 8 or 16))
		{
			throw new ArgumentException(PdfMessages.PdfImageInvalid, nameof(image));
		}

		string colorSpace = image.ColorSpace switch
		{
			PdfColorSpace.Rgb  => "/DeviceRGB",
			PdfColorSpace.Cmyk => "/DeviceCMYK",
			_                  => "/DeviceGray",
		};

		StringBuilder entries = new StringBuilder()
			.Append("/Type /XObject /Subtype /Image /Width ").Append(image.Width.ToString(CultureInfo.InvariantCulture))
			.Append(" /Height ").Append(image.Height.ToString(CultureInfo.InvariantCulture))
			.Append(" /ColorSpace ").Append(colorSpace)
			.Append(" /BitsPerComponent ").Append(image.BitsPerComponent.ToString(CultureInfo.InvariantCulture));

		if (image.Filter is not null)
		{
			entries.Append(" /Filter /").Append(image.Filter);
		}

		if (image.DecodeParameters is not null)
		{
			entries.Append(" /DecodeParms ").Append(image.DecodeParameters);
		}

		if (image.Decode is not null)
		{
			entries.Append(" /Decode ").Append(image.Decode);
		}

		int number = this.objects.ReserveObject();
		this.objects.WriteStream(number, entries.ToString(), image.Encoding, image.WriteData);

		return new PdfImageObject(number);
	}

	/// <summary>
	/// Draws an image already in the file on the page, through a transformation of the unit square it fills.
	/// </summary>
	/// <param name="image">The image's object, from <see cref="AddImage"/>.</param>
	/// <param name="matrix">Maps the unit square, whose top edge is the image's first row, to the page, in points.</param>
	/// <exception cref="InvalidOperationException">No page is started, or a path is open.</exception>
	public void DrawImage(PdfImageObject image, PdfMatrix matrix)
	{
		PdfPageContent current = this.RequirePageOutsidePath();
		int index = current.Images.FindIndex(entry => entry.Number == image.Number);
		string name;

		if (index >= 0)
		{
			name = current.Images[index].Name;
		}
		else
		{
			name = "Im" + current.Images.Count.ToString(CultureInfo.InvariantCulture);
			current.Images.Add((name, image.Number));
		}

		// Map the unit square the image fills to the page, then draw it (8.9.4)
		current.Content
			.Append("q ").Append(PdfSyntax.FormatNumber(matrix.A))
			.Append(' ').Append(PdfSyntax.FormatNumber(matrix.B))
			.Append(' ').Append(PdfSyntax.FormatNumber(matrix.C))
			.Append(' ').Append(PdfSyntax.FormatNumber(matrix.D))
			.Append(' ').Append(PdfSyntax.FormatNumber(matrix.E))
			.Append(' ').Append(PdfSyntax.FormatNumber(matrix.F))
			.Append(" cm /").Append(name).Append(" Do Q\n");
	}

	/// <summary>
	/// Draws a line of text in Courier on the page.
	/// </summary>
	/// <param name="text">The text, in characters <see cref="PdfWinAnsiEncoding"/> encodes.</param>
	/// <param name="x">Its left, in points.</param>
	/// <param name="y">Its baseline, in points.</param>
	/// <param name="fontSize">Its size, in points.</param>
	/// <exception cref="ArgumentException">A character isn't one Courier shows without being embedded.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The size isn't positive, or isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void DrawText(string text, double x, double y, double fontSize)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfNotPositive(fontSize);

		PdfPageContent current = this.RequirePageOutsidePath();

		if (!PdfWinAnsiEncoding.TryEncode(text, out byte[] bytes, out int unsupportedIndex))
		{
			string code = "U+" + ((int)text[unsupportedIndex]).ToString("X4", CultureInfo.InvariantCulture);

			throw new ArgumentException(PdfMessages.FormatPdfTextCharacterUnsupported(code, unsupportedIndex), nameof(text));
		}

		string font = this.UseFont(current, PdfStandardFont.Courier);

		current.Content
			.Append("BT /").Append(font).Append(' ').Append(PdfSyntax.FormatNumber(fontSize))
			.Append(" Tf ").Append(PdfSyntax.FormatNumber(x)).Append(' ').Append(PdfSyntax.FormatNumber(y))
			.Append(" Td ").Append(PdfSyntax.FormatString(bytes)).Append(" Tj ET\n");
	}

	/// <summary>
	/// Draws a line of text in one of the standard 14 fonts, in the current fill colour, as pieces with kerning
	/// between them (PDF's <c>TJ</c>, ISO 32000-1, 9.4.3).
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="fontSize">Its size, in points.</param>
	/// <param name="x">The text's left, in points.</param>
	/// <param name="y">Its baseline, in points.</param>
	/// <param name="segments">The text, in the font's encoding, and the kerning after each piece.</param>
	/// <param name="characterSpacing">Space added after every character, in points; 0 for none.</param>
	/// <param name="wordSpacing">Space added after every space character, in points, as justified text needs; 0 for
	/// none.</param>
	/// <exception cref="ArgumentNullException"><paramref name="segments"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The size isn't positive and finite, a spacing or an adjustment
	/// isn't finite, or the font isn't one of the 14.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void DrawText(PdfStandardFont font, double fontSize, double x, double y, IReadOnlyList<PdfTextSegment> segments, double characterSpacing = 0, double wordSpacing = 0)
	{
		ArgumentNullException.ThrowIfNull(segments);
		ArgumentOutOfRangeException.ThrowIfNotPositive(fontSize);
		ArgumentOutOfRangeException.ThrowIfNotFinite(characterSpacing, nameof(characterSpacing));
		ArgumentOutOfRangeException.ThrowIfNotFinite(wordSpacing, nameof(wordSpacing));
		ArgumentOutOfRangeException.ThrowIfNotFinite(x, nameof(x));
		ArgumentOutOfRangeException.ThrowIfNotFinite(y, nameof(y));

		_ = PdfStandardFonts.GetBaseFont(font);

		PdfPageContent current = this.RequirePageOutsidePath();
		string name = this.UseFont(current, font);

		StringBuilder shown = new StringBuilder("[");

		foreach (PdfTextSegment segment in segments)
		{
			ArgumentOutOfRangeException.ThrowIfNotFinite(segment.AdjustmentAfter, nameof(segments));

			shown.Append(PdfSyntax.FormatString(segment.Text.Span));

			if (segment.AdjustmentAfter != 0)
			{
				shown.Append(' ').Append(PdfSyntax.FormatNumber(segment.AdjustmentAfter)).Append(' ');
			}
		}

		shown.Append(']');

		// Character and word spacing are part of the graphics state and outlast ET, so text that sets them is drawn
		// in a state of its own, restored afterwards (9.3)
		bool spaced = characterSpacing != 0 || wordSpacing != 0;

		current.Content
			.Append(spaced ? "q BT /" : "BT /").Append(name).Append(' ').Append(PdfSyntax.FormatNumber(fontSize)).Append(" Tf ");

		if (characterSpacing != 0)
		{
			current.Content.Append(PdfSyntax.FormatNumber(characterSpacing)).Append(" Tc ");
		}

		if (wordSpacing != 0)
		{
			current.Content.Append(PdfSyntax.FormatNumber(wordSpacing)).Append(" Tw ");
		}

		current.Content
			.Append(PdfSyntax.FormatNumber(x)).Append(' ').Append(PdfSyntax.FormatNumber(y))
			.Append(" Td ").Append(shown).Append(spaced ? " TJ ET Q\n" : " TJ ET\n");
	}

	/// <summary>
	/// Draws a line of text in an embedded font, in the current fill colour, as glyphs with kerning between them (PDF's
	/// <c>TJ</c>, ISO 32000-1, 9.4.3). The font is embedded when the document ends, with the glyphs its pages used.
	/// </summary>
	/// <param name="font">The font. The same instance is the same PDF font throughout the document.</param>
	/// <param name="fontSize">Its size, in points.</param>
	/// <param name="x">The text's left, in points.</param>
	/// <param name="y">Its baseline, in points.</param>
	/// <param name="glyphs">The glyphs, the characters they show, and the kerning after each.</param>
	/// <param name="characterSpacing">Space added after every glyph, in points; 0 for none.</param>
	/// <param name="wordSpacing">Space added after every glyph that shows a space, in points, as justified text needs;
	/// 0 for none. Written as <c>TJ</c>'s adjustments, as <c>Tw</c> acts only on one-byte codes (9.3.3).</param>
	/// <param name="slant">How far the glyphs lean right for each unit up, as a made italic's do; 0 for upright.</param>
	/// <param name="isStroked">Whether the glyphs' outlines are stroked, in the stroke colour and line width set, as
	/// well as filled, as a made bold's are.</param>
	/// <exception cref="ArgumentNullException"><paramref name="font"/> or <paramref name="glyphs"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The size isn't positive and finite, a position, a spacing or an
	/// adjustment isn't finite, or a character isn't a Unicode scalar value.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void DrawText(IPdfEmbeddedFont font, double fontSize, double x, double y, IReadOnlyList<PdfGlyph> glyphs, double characterSpacing = 0, double wordSpacing = 0, double slant = 0, bool isStroked = false)
	{
		ArgumentNullException.ThrowIfNull(font);
		ArgumentNullException.ThrowIfNull(glyphs);
		ArgumentOutOfRangeException.ThrowIfNotPositive(fontSize);
		ArgumentOutOfRangeException.ThrowIfNotFinite(characterSpacing, nameof(characterSpacing));
		ArgumentOutOfRangeException.ThrowIfNotFinite(wordSpacing, nameof(wordSpacing));
		ArgumentOutOfRangeException.ThrowIfNotFinite(slant, nameof(slant));
		ArgumentOutOfRangeException.ThrowIfNotFinite(x, nameof(x));
		ArgumentOutOfRangeException.ThrowIfNotFinite(y, nameof(y));

		// Checked before any glyph is given a code, so a refused line leaves the font as it was
		foreach (PdfGlyph glyph in glyphs)
		{
			ArgumentOutOfRangeException.ThrowIfNotFinite(glyph.AdjustmentAfter, nameof(glyphs));

			if (!Rune.IsValid(glyph.Character))
			{
				throw new ArgumentOutOfRangeException(nameof(glyphs), glyph.Character, null);
			}
		}

		PdfPageContent current = this.RequirePageOutsidePath();
		PdfFontResource resource = this.UseFont(current, font);

		// Each code two bytes, in hexadecimal; word spacing moves on after each space as kerning does, in thousandths
		// of the size
		double spaceAdjustment = -wordSpacing * 1000 / fontSize;
		StringBuilder shown = new StringBuilder("[");
		bool isOpen = false;

		foreach (PdfGlyph glyph in glyphs)
		{
			ushort code = resource.UseGlyph(glyph.Glyph, glyph.Character);
			shown.Append(isOpen ? string.Empty : "<").Append(code.ToString("X4", CultureInfo.InvariantCulture));
			isOpen = true;

			double adjustment = glyph.AdjustmentAfter + (glyph.Character == ' ' ? spaceAdjustment : 0);

			if (adjustment != 0)
			{
				shown.Append("> ").Append(PdfSyntax.FormatNumber(adjustment)).Append(' ');
				isOpen = false;
			}
		}

		shown.Append(isOpen ? ">]" : "]");

		// Character spacing and the rendering mode outlast ET, so text that sets them is drawn in a state of its own
		// (9.3); a slant is the text matrix's, which BT sets again (9.4.2)
		bool spaced = characterSpacing != 0;
		bool ownState = spaced || isStroked;

		current.Content
			.Append(ownState ? "q BT /" : "BT /").Append(resource.Name).Append(' ').Append(PdfSyntax.FormatNumber(fontSize)).Append(" Tf ");

		if (spaced)
		{
			current.Content.Append(PdfSyntax.FormatNumber(characterSpacing)).Append(" Tc ");
		}

		if (isStroked)
		{
			current.Content.Append("2 Tr ");
		}

		if (slant != 0)
		{
			current.Content.Append("1 0 ").Append(PdfSyntax.FormatNumber(slant)).Append(" 1 ");
		}

		current.Content
			.Append(PdfSyntax.FormatNumber(x)).Append(' ').Append(PdfSyntax.FormatNumber(y))
			.Append(slant != 0 ? " Tm " : " Td ").Append(shown).Append(ownState ? " TJ ET Q\n" : " TJ ET\n");
	}

	/// <summary>
	/// Saves the graphics state, PDF's <c>q</c>, so the colours, line styles, transformation and clipping set after it
	/// are undone by <see cref="RestoreState"/>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SaveState()
	{
		PdfPageContent current = this.RequirePageOutsidePath();

		current.SavedStates++;
		current.Content.Append("q\n");
	}

	/// <summary>
	/// Restores the graphics state last saved, PDF's <c>Q</c>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, a path is being built, or no state is
	/// saved.</exception>
	public void RestoreState()
	{
		PdfPageContent current = this.RequirePageOutsidePath();

		if (current.SavedStates == 0)
		{
			throw new InvalidOperationException(PdfMessages.PdfGraphicsStateUnbalanced);
		}

		current.SavedStates--;
		current.Content.Append("Q\n");
	}

	/// <summary>
	/// Transforms what is drawn after it, PDF's <c>cm</c>: positions are mapped through the matrix, then through the
	/// transformation already in place.
	/// </summary>
	/// <param name="matrix">The matrix.</param>
	/// <exception cref="ArgumentOutOfRangeException">A component isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void Transform(PdfMatrix matrix)
	{
		ArgumentOutOfRangeException.ThrowIfAnyNotFinite(nameof(matrix), matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F);

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content
			.Append(PdfSyntax.FormatNumber(matrix.A)).Append(' ').Append(PdfSyntax.FormatNumber(matrix.B)).Append(' ')
			.Append(PdfSyntax.FormatNumber(matrix.C)).Append(' ').Append(PdfSyntax.FormatNumber(matrix.D)).Append(' ')
			.Append(PdfSyntax.FormatNumber(matrix.E)).Append(' ').Append(PdfSyntax.FormatNumber(matrix.F)).Append(" cm\n");
	}

	/// <summary>
	/// Sets the colour areas and text are filled in: in DeviceGray when its components are equal, so a printer prints
	/// a grey with black alone, and in DeviceRGB otherwise.
	/// </summary>
	/// <param name="red">Its red, from 0 to 1.</param>
	/// <param name="green">Its green, from 0 to 1.</param>
	/// <param name="blue">Its blue, from 0 to 1.</param>
	/// <exception cref="ArgumentOutOfRangeException">A component isn't from 0 to 1.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SetFillColor(double red, double green, double blue)
	{
		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content.Append(PdfDocumentWriter.FormatColor(red, green, blue, stroke: false)).Append('\n');
	}

	/// <summary>
	/// Sets the colour lines are stroked in, as <see cref="SetFillColor"/> sets the fill.
	/// </summary>
	/// <param name="red">Its red, from 0 to 1.</param>
	/// <param name="green">Its green, from 0 to 1.</param>
	/// <param name="blue">Its blue, from 0 to 1.</param>
	/// <exception cref="ArgumentOutOfRangeException">A component isn't from 0 to 1.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SetStrokeColor(double red, double green, double blue)
	{
		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content.Append(PdfDocumentWriter.FormatColor(red, green, blue, stroke: true)).Append('\n');
	}

	/// <summary>
	/// Sets the width lines are stroked at, PDF's <c>w</c>.
	/// </summary>
	/// <param name="width">The width, in points; 0 for the thinnest line the device can draw.</param>
	/// <exception cref="ArgumentOutOfRangeException">The width is negative, or isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SetLineWidth(double width)
	{
		if (!double.IsFinite(width) || width < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(width), width, null);
		}

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content.Append(PdfSyntax.FormatNumber(width)).Append(" w\n");
	}

	/// <summary>
	/// Sets how the ends of stroked lines are drawn, PDF's <c>J</c>.
	/// </summary>
	/// <param name="cap">The style.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="cap"/> isn't a style.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SetLineCap(PdfLineCap cap)
	{
		if (cap is not (PdfLineCap.Butt or PdfLineCap.Round or PdfLineCap.ProjectingSquare))
		{
			throw new ArgumentOutOfRangeException(nameof(cap), cap, null);
		}

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content.Append(((int)cap).ToString(CultureInfo.InvariantCulture)).Append(" J\n");
	}

	/// <summary>
	/// Sets how the corners of stroked paths are drawn, PDF's <c>j</c>.
	/// </summary>
	/// <param name="join">The style.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="join"/> isn't a style.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SetLineJoin(PdfLineJoin join)
	{
		if (join is not (PdfLineJoin.Miter or PdfLineJoin.Round or PdfLineJoin.Bevel))
		{
			throw new ArgumentOutOfRangeException(nameof(join), join, null);
		}

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content.Append(((int)join).ToString(CultureInfo.InvariantCulture)).Append(" j\n");
	}

	/// <summary>
	/// Sets the dashes lines are stroked with, PDF's <c>d</c> (8.4.3.6).
	/// </summary>
	/// <param name="lengths">The lengths of the dashes and the gaps between them, in turn, in points; empty for a
	/// solid line.</param>
	/// <param name="phase">How far into the pattern each line starts, in points.</param>
	/// <exception cref="ArgumentNullException"><paramref name="lengths"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A length is negative or not finite, or every length is 0.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The phase is negative, or isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or a path is being built.</exception>
	public void SetDash(IReadOnlyList<double> lengths, double phase)
	{
		ArgumentNullException.ThrowIfNull(lengths);

		if (lengths.Any(length => !double.IsFinite(length) || length < 0) || (lengths.Count > 0 && lengths.All(length => length == 0)))
		{
			throw new ArgumentException(PdfMessages.PdfDashPatternInvalid, nameof(lengths));
		}

		if (!double.IsFinite(phase) || phase < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(phase), phase, null);
		}

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content
			.Append('[').Append(string.Join(' ', lengths.Select(PdfSyntax.FormatNumber))).Append("] ")
			.Append(PdfSyntax.FormatNumber(phase)).Append(" d\n");
	}

	/// <summary>
	/// Starts a path, or a new part of one, at a point, PDF's <c>m</c>.
	/// </summary>
	/// <param name="x">The point's distance from the left, in points.</param>
	/// <param name="y">Its distance from the bottom, in points.</param>
	/// <exception cref="ArgumentOutOfRangeException">A coordinate isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void MoveTo(double x, double y)
	{
		ArgumentOutOfRangeException.ThrowIfAnyNotFinite(nameof(x), x, y);

		PdfPageContent current = this.RequirePage();

		current.Content.Append(PdfSyntax.FormatNumber(x)).Append(' ').Append(PdfSyntax.FormatNumber(y)).Append(" m\n");
		current.IsPathOpen = true;
	}

	/// <summary>
	/// Adds a straight line to the path, from its current point, PDF's <c>l</c>.
	/// </summary>
	/// <param name="x">The line's end's distance from the left, in points.</param>
	/// <param name="y">Its distance from the bottom, in points.</param>
	/// <exception cref="ArgumentOutOfRangeException">A coordinate isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void LineTo(double x, double y)
	{
		ArgumentOutOfRangeException.ThrowIfAnyNotFinite(nameof(x), x, y);

		PdfPageContent current = this.RequirePath();

		current.Content.Append(PdfSyntax.FormatNumber(x)).Append(' ').Append(PdfSyntax.FormatNumber(y)).Append(" l\n");
	}

	/// <summary>
	/// Adds a cubic Bézier curve to the path, from its current point, PDF's <c>c</c>.
	/// </summary>
	/// <param name="x1">The first control point's distance from the left, in points.</param>
	/// <param name="y1">Its distance from the bottom.</param>
	/// <param name="x2">The second control point's distance from the left.</param>
	/// <param name="y2">Its distance from the bottom.</param>
	/// <param name="x3">The curve's end's distance from the left.</param>
	/// <param name="y3">Its distance from the bottom.</param>
	/// <exception cref="ArgumentOutOfRangeException">A coordinate isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
	{
		ArgumentOutOfRangeException.ThrowIfAnyNotFinite(nameof(x1), x1, y1, x2, y2, x3, y3);

		PdfPageContent current = this.RequirePath();

		current.Content
			.Append(PdfSyntax.FormatNumber(x1)).Append(' ').Append(PdfSyntax.FormatNumber(y1)).Append(' ')
			.Append(PdfSyntax.FormatNumber(x2)).Append(' ').Append(PdfSyntax.FormatNumber(y2)).Append(' ')
			.Append(PdfSyntax.FormatNumber(x3)).Append(' ').Append(PdfSyntax.FormatNumber(y3)).Append(" c\n");
	}

	/// <summary>
	/// Adds a rectangle to the path as a closed part of its own, PDF's <c>re</c>, starting a path if none is.
	/// </summary>
	/// <param name="x">Its left, in points.</param>
	/// <param name="y">Its bottom, in points.</param>
	/// <param name="width">Its width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <exception cref="ArgumentOutOfRangeException">A value isn't finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void AppendRectangle(double x, double y, double width, double height)
	{
		ArgumentOutOfRangeException.ThrowIfAnyNotFinite(nameof(x), x, y, width, height);

		PdfPageContent current = this.RequirePage();

		current.Content.Append(PdfDocumentWriter.FormatRectangle(x, y, width, height)).Append('\n');
		current.IsPathOpen = true;
	}

	/// <summary>
	/// Closes the path's current part with a straight line back to where it started, PDF's <c>h</c>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void ClosePath()
	{
		PdfPageContent current = this.RequirePath();

		current.Content.Append("h\n");
	}

	/// <summary>
	/// Fills the path in the fill colour and ends it, PDF's <c>f</c> or <c>f*</c>.
	/// </summary>
	/// <param name="evenOdd">Whether to fill by the even-odd rule, so overlapping parts leave holes, rather than the
	/// nonzero winding rule.</param>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void FillPath(bool evenOdd = false)
	{
		this.EndPathWith(evenOdd ? "f*" : "f");
	}

	/// <summary>
	/// Strokes the path in the stroke colour and line style and ends it, PDF's <c>S</c>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void StrokePath()
	{
		this.EndPathWith("S");
	}

	/// <summary>
	/// Fills, then strokes, the path and ends it, PDF's <c>B</c>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void FillAndStrokePath()
	{
		this.EndPathWith("B");
	}

	/// <summary>
	/// Clips what is drawn after it to the inside of the path, until the graphics state is restored, and ends the path
	/// without painting it, PDF's <c>W n</c>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void ClipPath()
	{
		this.EndPathWith("W n");
	}

	/// <summary>
	/// Ends the path without painting it, PDF's <c>n</c>.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	public void EndPath()
	{
		this.EndPathWith("n");
	}

	/// <summary>
	/// Fills a rectangle on the page in a colour: in DeviceGray when its components are equal, so a printer prints a
	/// grey with black alone, and in DeviceRGB otherwise.
	/// </summary>
	/// <param name="x">Its left, in points.</param>
	/// <param name="y">Its bottom, in points.</param>
	/// <param name="width">Its width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <param name="red">The colour's red, from 0 to 1.</param>
	/// <param name="green">Its green, from 0 to 1.</param>
	/// <param name="blue">Its blue, from 0 to 1.</param>
	/// <exception cref="ArgumentOutOfRangeException">A size isn't positive and finite, or a component isn't from 0 to
	/// 1.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void FillRectangle(double x, double y, double width, double height, double red, double green, double blue)
	{
		ArgumentOutOfRangeException.ThrowIfNotPositive(width);
		ArgumentOutOfRangeException.ThrowIfNotPositive(height);
		ArgumentOutOfRangeException.ThrowIfNotComponent(red);
		ArgumentOutOfRangeException.ThrowIfNotComponent(green);
		ArgumentOutOfRangeException.ThrowIfNotComponent(blue);

		PdfPageContent current = this.RequirePageOutsidePath();

		// The fill colour, then the rectangle filled (8.6.4, 8.5.2)
		string color = red == green && green == blue
			? PdfSyntax.FormatNumber(red) + " g"
			: PdfSyntax.FormatNumber(red) + " " + PdfSyntax.FormatNumber(green) + " " + PdfSyntax.FormatNumber(blue) + " rg";

		current.Content
			.Append("q ").Append(color)
			.Append(' ').Append(PdfDocumentWriter.FormatRectangle(x, y, width, height))
			.Append(" f Q\n");
	}

	/// <summary>
	/// Draws a rectangle's outline on the page in black.
	/// </summary>
	/// <param name="x">Its left, in points.</param>
	/// <param name="y">Its bottom, in points.</param>
	/// <param name="width">Its width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <param name="lineWidth">The line's width, in points, centred on the rectangle's edge.</param>
	/// <exception cref="ArgumentOutOfRangeException">A size or the line's width isn't positive and finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void StrokeRectangle(double x, double y, double width, double height, double lineWidth)
	{
		ArgumentOutOfRangeException.ThrowIfNotPositive(width);
		ArgumentOutOfRangeException.ThrowIfNotPositive(height);
		ArgumentOutOfRangeException.ThrowIfNotPositive(lineWidth);

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content
			.Append("q ").Append(PdfSyntax.FormatNumber(lineWidth)).Append(" w 0 G ")
			.Append(PdfDocumentWriter.FormatRectangle(x, y, width, height))
			.Append(" S Q\n");
	}

	/// <summary>
	/// Draws a straight line on the page in black.
	/// </summary>
	/// <param name="x1">Its start's distance from the left, in points.</param>
	/// <param name="y1">Its start's distance from the bottom, in points.</param>
	/// <param name="x2">Its end's distance from the left, in points.</param>
	/// <param name="y2">Its end's distance from the bottom, in points.</param>
	/// <param name="lineWidth">The line's width, in points.</param>
	/// <exception cref="ArgumentOutOfRangeException">The line's width isn't positive and finite.</exception>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	public void DrawLine(double x1, double y1, double x2, double y2, double lineWidth)
	{
		ArgumentOutOfRangeException.ThrowIfNotPositive(lineWidth);

		PdfPageContent current = this.RequirePageOutsidePath();

		current.Content
			.Append("q ").Append(PdfSyntax.FormatNumber(lineWidth)).Append(" w 0 G ")
			.Append(PdfSyntax.FormatNumber(x1)).Append(' ').Append(PdfSyntax.FormatNumber(y1)).Append(" m ")
			.Append(PdfSyntax.FormatNumber(x2)).Append(' ').Append(PdfSyntax.FormatNumber(y2)).Append(" l S Q\n");
	}

	/// <summary>
	/// Ends the page: writes its content and the page object.
	/// </summary>
	/// <exception cref="InvalidOperationException">No page is started, a path is being built, or a graphics state is
	/// still saved.</exception>
	public void EndPage()
	{
		PdfPageContent current = this.RequirePageOutsidePath();

		if (current.SavedStates != 0)
		{
			throw new InvalidOperationException(PdfMessages.PdfGraphicsStateUnbalanced);
		}

		byte[] content = Encoding.ASCII.GetBytes(current.Content.ToString());
		int contentNumber = this.objects.ReserveObject();
		this.objects.WriteStream(contentNumber, string.Empty, PdfStreamEncoding.Flate, stream => stream.Write(content));

		StringBuilder resources = new StringBuilder("<< ");

		if (current.Fonts.Count > 0)
		{
			resources.Append("/Font << ");

			foreach (PdfFontResource font in current.Fonts)
			{
				font.Number ??= this.objects.ReserveObject();
				resources.Append('/').Append(font.Name).Append(' ').Append(PdfDocumentWriter.Reference(font.Number.Value)).Append(' ');
			}

			resources.Append(">> ");
		}

		if (current.Images.Count > 0)
		{
			resources.Append("/XObject << ");

			foreach ((string name, int number) in current.Images)
			{
				resources.Append('/').Append(name).Append(' ').Append(PdfDocumentWriter.Reference(number)).Append(' ');
			}

			resources.Append(">> ");
		}

		resources.Append(">>");

		int pageNumber = this.objects.ReserveObject();

		this.objects.WriteObject
		(
			pageNumber,
			"<< /Type /Page /Parent " + PdfDocumentWriter.Reference(this.pagesNumber)
			+ " /MediaBox [0 0 " + PdfSyntax.FormatNumber(current.Width) + " " + PdfSyntax.FormatNumber(current.Height) + "]"
			+ (this.pageRotation == 0 ? string.Empty : " /Rotate " + this.pageRotation.ToString(CultureInfo.InvariantCulture))
			+ " /Resources " + resources
			+ " /Contents " + PdfDocumentWriter.Reference(contentNumber) + " >>"
		);

		this.pageNumbers.Add(pageNumber);
		this.page = null;
	}

	/// <summary>
	/// Ends the document: writes the fonts, the page tree, the catalog, the information dictionary and the
	/// cross-reference table.
	/// </summary>
	/// <exception cref="InvalidOperationException">A page is still started, or no page was written.</exception>
	public void Complete()
	{
		if (this.page is not null)
		{
			throw new InvalidOperationException(PdfMessages.PdfPageNotEnded);
		}

		if (this.pageNumbers.Count == 0)
		{
			throw new InvalidOperationException(PdfMessages.PdfDocumentWithoutPages);
		}

		// The standard 14 needn't be embedded; all but Symbol and ZapfDingbats show WinAnsiEncoding's characters, and
		// those two their own (9.6.2.2)
		foreach (PdfFontResource font in this.fonts.Where(font => font.Number is not null))
		{
			if (font.Embedded is not null)
			{
				this.WriteEmbeddedFont(font);

				continue;
			}

			string encoding = PdfStandardFonts.UsesWinAnsiEncoding(font.Font) ? " /Encoding /WinAnsiEncoding" : string.Empty;

			this.objects.WriteObject(font.Number!.Value, "<< /Type /Font /Subtype /Type1 /BaseFont /" + PdfStandardFonts.GetBaseFont(font.Font) + encoding + " >>");
		}

		string kids = string.Join(' ', this.pageNumbers.Select(PdfDocumentWriter.Reference));

		this.objects.WriteObject
		(
			this.pagesNumber,
			"<< /Type /Pages /Kids [" + kids + "] /Count " + this.pageNumbers.Count.ToString(CultureInfo.InvariantCulture) + " >>"
		);

		this.objects.WriteObject(this.catalogNumber, "<< /Type /Catalog /Pages " + PdfDocumentWriter.Reference(this.pagesNumber) + " >>");

		int infoNumber = this.objects.ReserveObject();
		this.objects.WriteObject(infoNumber, "<< " + this.FormatInformation() + "/Producer (Latiprimere) >>");
		this.objects.Finish(this.catalogNumber, infoNumber);
	}

	/// <summary>
	/// Releases the writer. The output isn't closed: it belongs to the caller.
	/// </summary>
	public void Dispose()
	{
		this.objects.Dispose();
	}

	/// <summary>
	/// Writes a reference to an object.
	/// </summary>
	/// <param name="number">The object's number.</param>
	/// <returns>The reference, such as <c>7 0 R</c>.</returns>
	private static string Reference(int number)
	{
		return number.ToString(CultureInfo.InvariantCulture) + " 0 R";
	}

	/// <summary>
	/// Makes a font's PostScript name fit to be a PDF name: printable ASCII other than PDF's delimiters, at most 56
	/// characters, so a subset's tag and the name stay under PDF's 127 (Annex C) and PostScript's 63.
	/// </summary>
	/// <param name="postScriptName">The name, from the font.</param>
	/// <returns>The name, or <c>Embedded</c> if nothing of it is left.</returns>
	private static string FormatFontName(string postScriptName)
	{
		StringBuilder name = new StringBuilder();

		foreach (char character in postScriptName)
		{
			if (character is > ' ' and < '\x7F' and not ('(' or ')' or '<' or '>' or '[' or ']' or '{' or '}' or '/' or '%' or '#') && name.Length < 56)
			{
				name.Append(character);
			}
		}

		return name.Length > 0 ? name.ToString() : "Embedded";
	}

	/// <summary>
	/// Makes a subset's tag: six capital letters from the glyphs it holds and its font's name, so the same subset has
	/// the same tag, and different subsets of a font, in documents merged later, almost always differ (9.6.4).
	/// </summary>
	/// <param name="glyphs">The subset's glyphs, by code.</param>
	/// <param name="name">The font's name.</param>
	/// <returns>The tag, such as <c>KQXBRA</c>.</returns>
	private static string FormatSubsetTag(List<ushort> glyphs, string name)
	{
		// FNV-1a, 64 bits
		ulong hash = 14695981039346656037;

		foreach (char character in name)
		{
			hash = (hash ^ character) * 1099511628211;
		}

		foreach (ushort glyph in glyphs)
		{
			hash = (hash ^ glyph) * 1099511628211;
		}

		char[] tag = new char[6];

		for (int index = 0; index < tag.Length; index++)
		{
			tag[index] = (char)('A' + (int)(hash % 26));
			hash /= 26;
		}

		return new string(tag);
	}

	/// <summary>
	/// Writes a <c>ToUnicode</c> CMap: each code, two bytes, mapped to the character it showed, in UTF-16 (9.10.3).
	/// </summary>
	/// <param name="characters">Each code's character, a code point, or -1 for none.</param>
	/// <returns>The CMap.</returns>
	private static string FormatToUnicode(List<int> characters)
	{
		List<int> codes = Enumerable.Range(0, characters.Count).Where(code => characters[code] >= 0).ToList();
		StringBuilder map = new StringBuilder();

		map.Append("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n")
			.Append("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n")
			.Append("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n")
			.Append("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");

		// At most 100 mappings a block (Adobe's technical note 5014)
		for (int start = 0; start < codes.Count; start += 100)
		{
			int count = Math.Min(100, codes.Count - start);
			map.Append(count.ToString(CultureInfo.InvariantCulture)).Append(" beginbfchar\n");

			for (int index = start; index < start + count; index++)
			{
				int code = codes[index];
				map.Append('<').Append(code.ToString("X4", CultureInfo.InvariantCulture)).Append("> <");

				foreach (char unit in new Rune(characters[code]).ToString())
				{
					map.Append(((int)unit).ToString("X4", CultureInfo.InvariantCulture));
				}

				map.Append(">\n");
			}

			map.Append("endbfchar\n");
		}

		map.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");

		return map.ToString();
	}

	/// <summary>
	/// Writes the operator that sets a fill or stroke colour, after checking its components.
	/// </summary>
	/// <param name="red">Its red, from 0 to 1.</param>
	/// <param name="green">Its green, from 0 to 1.</param>
	/// <param name="blue">Its blue, from 0 to 1.</param>
	/// <param name="stroke">Whether it is the stroke colour, rather than the fill.</param>
	/// <returns>The operator and its operands, such as <c>0.5 g</c> or <c>1 0 0 RG</c>.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A component isn't from 0 to 1.</exception>
	private static string FormatColor(double red, double green, double blue, bool stroke)
	{
		ArgumentOutOfRangeException.ThrowIfNotComponent(red);
		ArgumentOutOfRangeException.ThrowIfNotComponent(green);
		ArgumentOutOfRangeException.ThrowIfNotComponent(blue);

		return red == green && green == blue
			? PdfSyntax.FormatNumber(red) + (stroke ? " G" : " g")
			: PdfSyntax.FormatNumber(red) + " " + PdfSyntax.FormatNumber(green) + " " + PdfSyntax.FormatNumber(blue) + (stroke ? " RG" : " rg");
	}

	/// <summary>
	/// Writes a rectangle's <c>re</c> operator.
	/// </summary>
	/// <param name="x">Its left, in points.</param>
	/// <param name="y">Its bottom, in points.</param>
	/// <param name="width">Its width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <returns>The operator and its operands, such as <c>10 20 30 40 re</c>.</returns>
	private static string FormatRectangle(double x, double y, double width, double height)
	{
		return PdfSyntax.FormatNumber(x) + " " + PdfSyntax.FormatNumber(y) + " "
			   + PdfSyntax.FormatNumber(width) + " " + PdfSyntax.FormatNumber(height) + " re";
	}

	/// <summary>
	/// Writes the information dictionary's entries other than the producer.
	/// </summary>
	/// <returns>The entries set, each followed by a space, or empty.</returns>
	private string FormatInformation()
	{
		StringBuilder entries = new StringBuilder();

		foreach ((string key, string? value) in new[] { ("Title", this.Title), ("Author", this.Author), ("Subject", this.Subject), ("Creator", this.Creator) })
		{
			if (value is not null)
			{
				entries.Append('/').Append(key).Append(' ').Append(PdfSyntax.FormatTextString(value)).Append(' ');
			}
		}

		return entries.ToString();
	}

	/// <summary>
	/// Gets the resource name of a font on a page, naming the font the first time the document uses it.
	/// </summary>
	/// <param name="current">The page.</param>
	/// <param name="font">The font.</param>
	/// <returns>Its resource name, such as <c>F1</c>.</returns>
	private string UseFont(PdfPageContent current, PdfStandardFont font)
	{
		PdfFontResource? resource = this.fonts.Find(candidate => candidate.Embedded is null && candidate.Font == font);

		if (resource is null)
		{
			resource = new PdfFontResource(font, "F" + (this.fonts.Count + 1).ToString(CultureInfo.InvariantCulture));
			this.fonts.Add(resource);
		}

		if (!current.Fonts.Contains(resource))
		{
			current.Fonts.Add(resource);
		}

		return resource.Name;
	}

	/// <summary>
	/// Gets an embedded font's resource on a page, naming the font the first time the document uses it.
	/// </summary>
	/// <param name="current">The page.</param>
	/// <param name="font">The font.</param>
	/// <returns>Its resource.</returns>
	private PdfFontResource UseFont(PdfPageContent current, IPdfEmbeddedFont font)
	{
		PdfFontResource? resource = this.fonts.Find(candidate => ReferenceEquals(candidate.Embedded, font));

		if (resource is null)
		{
			resource = new PdfFontResource(font, "F" + (this.fonts.Count + 1).ToString(CultureInfo.InvariantCulture));
			this.fonts.Add(resource);
		}

		if (!current.Fonts.Contains(resource))
		{
			current.Fonts.Add(resource);
		}

		return resource;
	}

	/// <summary>
	/// Writes an embedded font: a Type0 font with <c>Identity-H</c> encoding, its CID font, descriptor, widths and
	/// program, and its <c>ToUnicode</c> map, so its text copies and searches (9.7, 9.10.3).
	/// </summary>
	/// <param name="font">The font's resource, with the glyphs the document used.</param>
	private void WriteEmbeddedFont(PdfFontResource font)
	{
		IPdfEmbeddedFont embedded = font.Embedded!;
		PdfFontProgram program = embedded.CreateProgram(font.Glyphs);
		bool isTrueType = embedded.Outlines == PdfFontOutlines.TrueType;

		// A subset's name starts with a tag of six capital letters, the same for the same glyphs (9.6.4)
		string name = PdfDocumentWriter.FormatFontName(embedded.PostScriptName);
		string baseFont = program.IsSubset ? PdfDocumentWriter.FormatSubsetTag(font.Glyphs, name) + "+" + name : name;

		int programNumber = this.objects.ReserveObject();
		this.objects.WriteStream
		(
			programNumber,
			isTrueType ? "/Length1 " + program.Data.Length.ToString(CultureInfo.InvariantCulture) : "/Subtype /CIDFontType0C",
			PdfStreamEncoding.Flate,
			stream => stream.Write(program.Data)
		);

		// Symbolic, as a CID font's glyphs are reached by code, not by a standard encoding (9.8.2)
		int flags = 4 | (embedded.IsFixedPitch ? 1 : 0) | (embedded.IsItalic ? 64 : 0);
		(double xMin, double yMin, double xMax, double yMax) = embedded.Bounds;
		int descriptorNumber = this.objects.ReserveObject();

		this.objects.WriteObject
		(
			descriptorNumber,
			"<< /Type /FontDescriptor /FontName /" + baseFont
			+ " /Flags " + flags.ToString(CultureInfo.InvariantCulture)
			+ " /FontBBox [" + PdfSyntax.FormatNumber(Math.Floor(xMin)) + " " + PdfSyntax.FormatNumber(Math.Floor(yMin))
			+ " " + PdfSyntax.FormatNumber(Math.Ceiling(xMax)) + " " + PdfSyntax.FormatNumber(Math.Ceiling(yMax)) + "]"
			+ " /ItalicAngle " + PdfSyntax.FormatNumber(embedded.ItalicAngle)
			+ " /Ascent " + PdfSyntax.FormatNumber(embedded.Ascender)
			+ " /Descent " + PdfSyntax.FormatNumber(embedded.Descender)
			+ " /CapHeight " + PdfSyntax.FormatNumber(embedded.CapHeight)
			+ " /StemV " + PdfSyntax.FormatNumber(embedded.StemWidth)
			+ (isTrueType ? " /FontFile2 " : " /FontFile3 ") + PdfDocumentWriter.Reference(programNumber) + " >>"
		);

		// A subset's glyph n is code n's; the whole font's glyphs are mapped from the codes, two bytes each (9.7.4.2)
		string glyphMap = string.Empty;

		if (isTrueType && program.IsSubset)
		{
			glyphMap = " /CIDToGIDMap /Identity";
		}
		else if (isTrueType)
		{
			byte[] map = new byte[font.Glyphs.Count * 2];

			for (int code = 0; code < font.Glyphs.Count; code++)
			{
				map[code * 2] = (byte)(font.Glyphs[code] >> 8);
				map[(code * 2) + 1] = (byte)font.Glyphs[code];
			}

			int mapNumber = this.objects.ReserveObject();
			this.objects.WriteStream(mapNumber, string.Empty, PdfStreamEncoding.Flate, stream => stream.Write(map));
			glyphMap = " /CIDToGIDMap " + PdfDocumentWriter.Reference(mapNumber);
		}

		StringBuilder widths = new StringBuilder("[0 [");

		for (int code = 0; code < font.Glyphs.Count; code++)
		{
			widths.Append(code == 0 ? string.Empty : " ").Append(PdfSyntax.FormatNumber(embedded.GetWidth(font.Glyphs[code])));
		}

		widths.Append("]]");

		int descendantNumber = this.objects.ReserveObject();

		this.objects.WriteObject
		(
			descendantNumber,
			"<< /Type /Font /Subtype " + (isTrueType ? "/CIDFontType2" : "/CIDFontType0") + " /BaseFont /" + baseFont
			+ " /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >>"
			+ " /FontDescriptor " + PdfDocumentWriter.Reference(descriptorNumber)
			+ " /W " + widths + glyphMap + " >>"
		);

		byte[] toUnicode = Encoding.ASCII.GetBytes(PdfDocumentWriter.FormatToUnicode(font.Characters));
		int toUnicodeNumber = this.objects.ReserveObject();
		this.objects.WriteStream(toUnicodeNumber, string.Empty, PdfStreamEncoding.Flate, stream => stream.Write(toUnicode));

		this.objects.WriteObject
		(
			font.Number!.Value,
			"<< /Type /Font /Subtype /Type0 /BaseFont /" + baseFont + " /Encoding /Identity-H"
			+ " /DescendantFonts [" + PdfDocumentWriter.Reference(descendantNumber) + "]"
			+ " /ToUnicode " + PdfDocumentWriter.Reference(toUnicodeNumber) + " >>"
		);
	}

	/// <summary>
	/// Paints or ends the path being built with an operator.
	/// </summary>
	/// <param name="operators">The operator, such as <c>f</c>.</param>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	private void EndPathWith(string operators)
	{
		PdfPageContent current = this.RequirePath();

		current.Content.Append(operators).Append('\n');
		current.IsPathOpen = false;
	}

	/// <summary>
	/// Gets the page being written, when a path is being built on it.
	/// </summary>
	/// <returns>The page.</returns>
	/// <exception cref="InvalidOperationException">No page is started, or no path is.</exception>
	private PdfPageContent RequirePath()
	{
		PdfPageContent current = this.RequirePage();

		return current.IsPathOpen ? current : throw new InvalidOperationException(PdfMessages.PdfPathNotStarted);
	}

	/// <summary>
	/// Gets the page being written, when no path is being built on it, as anything but a path's own operators would
	/// make the content stream invalid (8.5.2).
	/// </summary>
	/// <returns>The page.</returns>
	/// <exception cref="InvalidOperationException">No page is started, or a path is.</exception>
	private PdfPageContent RequirePageOutsidePath()
	{
		PdfPageContent current = this.RequirePage();

		return current.IsPathOpen ? throw new InvalidOperationException(PdfMessages.PdfPathNotPainted) : current;
	}

	/// <summary>
	/// Gets the page being written.
	/// </summary>
	/// <returns>The page.</returns>
	/// <exception cref="InvalidOperationException">No page is started.</exception>
	private PdfPageContent RequirePage()
	{
		return this.page ?? throw new InvalidOperationException(PdfMessages.PdfPageNotStarted);
	}
}
