using System.Text;
using Latiprimere.Documents.Fonts;

namespace Latiprimere.Documents.Text;

/// <summary>
/// The part of a line in one style: its codes, the characters they show, the kerning between them, and its width.
/// </summary>
/// <param name="Style">Its style.</param>
/// <param name="Font">Its font.</param>
/// <param name="Codes">The codes shown, in order.</param>
/// <param name="Characters">The character each code shows, a whole code point, for spaces, the ellipsis, and an
/// embedded font's <c>ToUnicode</c> map.</param>
/// <param name="KerningUnits">For each code, the kerning before it, in thousandths of the font's size; the first's is
/// 0.</param>
/// <param name="Width">Its width, in points, as drawn without extra word spacing.</param>
/// <param name="SpaceCount">How many spaces it holds, which justified text widens.</param>
internal sealed record TextFragment
(
	TextStyle              Style,
	IDocumentFont          Font,
	IReadOnlyList<ushort>  Codes,
	IReadOnlyList<Rune>    Characters,
	IReadOnlyList<double>  KerningUnits,
	double                 Width,
	int                    SpaceCount
);
