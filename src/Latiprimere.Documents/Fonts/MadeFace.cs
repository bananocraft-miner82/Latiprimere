using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A bold or italic face a family hasn't got, made from one it has (ADR 0089, D8, and question 2), as word processors
/// and browsers do: bold by stroking each glyph's outline as well as filling it, and italic by slanting it.
/// </summary>
/// <remarks>
/// <para>
/// It's drawn in the face it's made from, which the PDF embeds once for both. Bold's stroke is
/// <see cref="BoldStroke"/> of the size wide, so each glyph's ink grows by half that on every side, and its advance
/// widens by the stroke's width, so emboldened letters don't touch. Italic slants by <see cref="SlantAngle"/>, about
/// its baseline, so its advances don't change.
/// </para>
/// <para>
/// Everything else, its characters, kerning, heights and underline, is the face's it's made from.
/// </para>
/// </remarks>
internal sealed class MadeFace : IDocumentFont
{
	/// <summary>The bold stroke's width, as a fraction of the size.</summary>
	public const double BoldStroke = 1.0 / 30;

	/// <summary>How far italic slants, in degrees from upright.</summary>
	public const double SlantAngle = 12;

	/// <summary>
	/// Initialises a new instance of the <see cref="MadeFace"/> class.
	/// </summary>
	/// <param name="font">The face it's made from.</param>
	/// <param name="isBold">Whether it's emboldened.</param>
	/// <param name="isSlanted">Whether it's slanted.</param>
	public MadeFace(OpenTypeFont font, bool isBold, bool isSlanted)
	{
		this.Font = font;
		this.IsBold = isBold;
		this.IsSlanted = isSlanted;
		this.Name = font.Name + (isBold && isSlanted ? " (made bold italic)" : isBold ? " (made bold)" : " (made italic)");
	}

	/// <summary>Gets the face it's made from, which is embedded.</summary>
	public OpenTypeFont Font { get; }

	/// <summary>Gets a value indicating whether it's emboldened.</summary>
	public bool IsBold { get; }

	/// <summary>Gets a value indicating whether it's slanted.</summary>
	public bool IsSlanted { get; }

	/// <summary>Gets the slant, as the tangent of <see cref="SlantAngle"/>, or 0 if it isn't slanted.</summary>
	public double Slant
	{
		get
		{
			return this.IsSlanted ? Math.Tan(MadeFace.SlantAngle * Math.PI / 180) : 0;
		}
	}

	/// <inheritdoc/>
	public string Name { get; }

	/// <inheritdoc/>
	public double Ascender
	{
		get
		{
			return this.Font.Ascender;
		}
	}

	/// <inheritdoc/>
	public double Descender
	{
		get
		{
			return this.Font.Descender;
		}
	}

	/// <inheritdoc/>
	public double CapHeight
	{
		get
		{
			return this.Font.CapHeight;
		}
	}

	/// <inheritdoc/>
	public double XHeight
	{
		get
		{
			return this.Font.XHeight;
		}
	}

	/// <inheritdoc/>
	public double UnderlinePosition
	{
		get
		{
			return this.Font.UnderlinePosition;
		}
	}

	/// <inheritdoc/>
	public double UnderlineThickness
	{
		get
		{
			return this.Font.UnderlineThickness;
		}
	}

	/// <inheritdoc/>
	public bool TryEncode(Rune character, out ushort code)
	{
		return this.Font.TryEncode(character, out code);
	}

	/// <inheritdoc/>
	/// <remarks>Bold's advance is the face's, widened by its stroke.</remarks>
	public double GetAdvance(ushort code)
	{
		return this.Font.GetAdvance(code) + (this.IsBold ? MadeFace.BoldStroke * 1000 : 0);
	}

	/// <inheritdoc/>
	public double GetKerning(ushort first, ushort second)
	{
		return this.Font.GetKerning(first, second);
	}
}
