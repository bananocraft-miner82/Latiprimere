namespace Latiprimere.Documents.Commands;

/// <summary>
/// Where an <see cref="EscPosReceipt"/>'s lines, barcodes and images go across the paper (<c>ESC a</c>).
/// </summary>
public enum EscPosAlignment
{
	/// <summary>On the left.</summary>
	Left = 0,

	/// <summary>Centred.</summary>
	Center = 1,

	/// <summary>On the right.</summary>
	Right = 2,
}
