using System.Text;
using Latiprimere.Documents.Fonts;

namespace Latiprimere.Documents.Text;

/// <summary>
/// A character encoded in its font and measured, ready to be broken into lines.
/// </summary>
/// <param name="Character">The character, a whole code point, or the one printed in its place.</param>
/// <param name="Kind">What it does when lines are broken.</param>
/// <param name="Code">The code that shows it in its font.</param>
/// <param name="Font">Its font.</param>
/// <param name="Style">Its style.</param>
/// <param name="Advance">How far it moves the pen, in points, its letter spacing included.</param>
/// <param name="KerningUnits">The kerning between it and the character before it in the same run, in thousandths
/// of the font's size; negative brings them closer.</param>
internal readonly record struct ShapedCharacter
(
	Rune          Character,
	CharacterKind Kind,
	ushort        Code,
	IDocumentFont Font,
	TextStyle     Style,
	double        Advance,
	double        KerningUnits
)
{
	/// <summary>
	/// Gets the kerning before the character, in points.
	/// </summary>
	public double Kerning
	{
		get
		{
			return this.KerningUnits * this.Style.Size / 1000;
		}
	}
}
