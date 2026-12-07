namespace Latiprimere.Documents.Commands;

/// <summary>
/// Which of the printer's drawer connector pins opens the cash drawer (<c>ESC p</c>). Most drawers use pin 2.
/// </summary>
public enum EscPosDrawerPin
{
	/// <summary>Pin 2, the first drawer.</summary>
	Pin2 = 0,

	/// <summary>Pin 5, the second drawer.</summary>
	Pin5 = 1,
}
