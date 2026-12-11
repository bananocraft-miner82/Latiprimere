namespace Latiprimere.Documents.Commands;

/// <summary>
/// The printer's font an <see cref="EscPosReceipt"/>'s text is printed in (<c>ESC M</c>).
/// </summary>
public enum EscPosFont
{
	/// <summary>Font A, the larger: 12 × 24 dots on most printers, 48 characters across 80 mm paper.</summary>
	A = 0,

	/// <summary>Font B, the smaller: 9 × 17 dots on most printers, 64 characters across 80 mm paper.</summary>
	B = 1,
}
