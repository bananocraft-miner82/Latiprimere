namespace Latiprimere.Documents.Commands;

/// <summary>
/// The colour a <see cref="ZplLabel"/>'s shape is drawn in: black dots, or white over what is drawn before it.
/// </summary>
public enum ZplColor
{
	/// <summary>Black (<c>B</c>).</summary>
	Black = 0,

	/// <summary>White (<c>W</c>), which clears dots drawn before it.</summary>
	White = 1,
}
