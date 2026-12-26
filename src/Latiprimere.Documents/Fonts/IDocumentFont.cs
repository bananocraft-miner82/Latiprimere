using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A font text is measured and written in: which code shows each character, how wide each code is, and its kerning
/// (ADR 0078, D3). The standard 14 fonts implement it, their codes bytes; embedded fonts do too, their codes glyph
/// indexes (ADR 0089), so laying text out doesn't change.
/// </summary>
/// <remarks>Measurements are in thousandths of the font's size, as AFM and font files give them.</remarks>
internal interface IDocumentFont
{
	/// <summary>Gets the font's name, such as <c>Helvetica-Bold</c>, for messages.</summary>
	string Name { get; }

	/// <summary>Gets how far its tallest letters rise above the baseline.</summary>
	double Ascender { get; }

	/// <summary>Gets how far its descenders fall below the baseline, as a negative number.</summary>
	double Descender { get; }

	/// <summary>Gets the height of its capital letters.</summary>
	double CapHeight { get; }

	/// <summary>Gets the height of its lower-case x.</summary>
	double XHeight { get; }

	/// <summary>Gets where its underline's centre lies, below the baseline as a negative number.</summary>
	double UnderlinePosition { get; }

	/// <summary>Gets its underline's thickness.</summary>
	double UnderlineThickness { get; }

	/// <summary>
	/// Finds the code that shows a character.
	/// </summary>
	/// <param name="character">The character, a whole code point, so one past the Basic Multilingual Plane is one
	/// character, not two halves of a surrogate pair (ADR 0089, D6).</param>
	/// <param name="code">The code, or 0 if the font can't show it.</param>
	/// <returns>Whether it can.</returns>
	bool TryEncode(Rune character, out ushort code);

	/// <summary>
	/// Gets how far a code moves the pen.
	/// </summary>
	/// <param name="code">The code.</param>
	/// <returns>Its advance width.</returns>
	double GetAdvance(ushort code);

	/// <summary>
	/// Gets how much closer, or further apart, two codes are set when one follows the other.
	/// </summary>
	/// <param name="first">The first code.</param>
	/// <param name="second">The code after it.</param>
	/// <returns>The adjustment: negative brings them closer; 0 for none.</returns>
	double GetKerning(ushort first, ushort second);
}
