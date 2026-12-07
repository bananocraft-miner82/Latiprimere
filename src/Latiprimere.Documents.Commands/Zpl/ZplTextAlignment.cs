namespace Latiprimere.Documents.Commands;

/// <summary>
/// How the lines of a <see cref="ZplLabel.TextBlock"/> line up in its width.
/// </summary>
public enum ZplTextAlignment
{
	/// <summary>On the left (<c>L</c>).</summary>
	Left = 0,

	/// <summary>Centred (<c>C</c>).</summary>
	Center = 1,

	/// <summary>On the right (<c>R</c>).</summary>
	Right = 2,

	/// <summary>Spread to both edges, but for the last line (<c>J</c>).</summary>
	Justified = 3,
}
