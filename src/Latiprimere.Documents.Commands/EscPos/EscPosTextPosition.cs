namespace Latiprimere.Documents.Commands;

/// <summary>
/// Where an <see cref="EscPosReceipt"/>'s barcode prints its data as text (<c>GS H</c>).
/// </summary>
public enum EscPosTextPosition
{
	/// <summary>Not printed.</summary>
	None = 0,

	/// <summary>Above the bars.</summary>
	Above = 1,

	/// <summary>Below the bars.</summary>
	Below = 2,

	/// <summary>Above and below.</summary>
	Both = 3,
}
