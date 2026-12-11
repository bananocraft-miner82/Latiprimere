namespace Latiprimere.Documents.Commands;

/// <summary>
/// How far a <see cref="ZplLabel"/>'s text or barcode is turned, clockwise.
/// </summary>
public enum ZplRotation
{
	/// <summary>Upright (<c>N</c>).</summary>
	Normal = 0,

	/// <summary>A quarter turn clockwise (<c>R</c>).</summary>
	Rotated90 = 1,

	/// <summary>Upside down (<c>I</c>).</summary>
	Inverted = 2,

	/// <summary>A quarter turn anticlockwise, read from the bottom up (<c>B</c>).</summary>
	Rotated270 = 3,
}
