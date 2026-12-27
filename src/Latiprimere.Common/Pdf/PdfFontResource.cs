namespace Latiprimere;

/// <summary>
/// A font a <see cref="PdfDocumentWriter"/>'s pages use: one of the standard 14, or an embedded one with the codes
/// handed out to its glyphs; its resource name; and its object once a page has ended with it.
/// </summary>
internal sealed class PdfFontResource
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PdfFontResource"/> class, for one of the standard 14.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="name">Its resource name, such as <c>F1</c>.</param>
	public PdfFontResource(PdfStandardFont font, string name)
	{
		this.Font = font;
		this.Name = name;
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfFontResource"/> class, for an embedded font, with code 0 for
	/// its missing glyph.
	/// </summary>
	/// <param name="embedded">The font.</param>
	/// <param name="name">Its resource name, such as <c>F1</c>.</param>
	public PdfFontResource(IPdfEmbeddedFont embedded, string name)
	{
		this.Embedded = embedded;
		this.Name = name;
		this.Glyphs.Add(0);
		this.Characters.Add(-1);
		this.Codes.Add(0, 0);
	}

	/// <summary>Gets the font, if it's one of the standard 14.</summary>
	public PdfStandardFont Font { get; }

	/// <summary>Gets the font, if it's embedded; otherwise <see langword="null"/>.</summary>
	public IPdfEmbeddedFont? Embedded { get; }

	/// <summary>Gets its resource name.</summary>
	public string Name { get; }

	/// <summary>Gets or sets its object's number, reserved when the first page using it ends.</summary>
	public int? Number { get; set; }

	/// <summary>Gets an embedded font's glyphs, by code: each code's glyph in the font.</summary>
	public List<ushort> Glyphs { get; } = new List<ushort>();

	/// <summary>Gets the character each code first showed, a code point, or -1 for none.</summary>
	public List<int> Characters { get; } = new List<int>();

	/// <summary>Gets each glyph's code.</summary>
	public Dictionary<ushort, ushort> Codes { get; } = new Dictionary<ushort, ushort>();

	/// <summary>
	/// Gets the code for an embedded font's glyph, handing out the next if the document hasn't used it.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <param name="character">The character it shows, a code point, kept for the <c>ToUnicode</c> map if it's the
	/// first the code shows.</param>
	/// <returns>Its code.</returns>
	public ushort UseGlyph(ushort glyph, int character)
	{
		if (!this.Codes.TryGetValue(glyph, out ushort code))
		{
			// At most 65,536 glyphs, so every one has a code
			code = (ushort)this.Glyphs.Count;
			this.Codes.Add(glyph, code);
			this.Glyphs.Add(glyph);
			this.Characters.Add(character);
		}
		else if (this.Characters[code] < 0)
		{
			this.Characters[code] = character;
		}

		return code;
	}
}
