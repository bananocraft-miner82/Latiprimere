namespace Latiprimere.Documents.Commands;

/// <summary>
/// How much of a QR code can be damaged and still be read. More correction makes a larger symbol for the same data.
/// </summary>
public enum QrErrorCorrection
{
	/// <summary>About 7% can be damaged (L).</summary>
	Low = 0,

	/// <summary>About 15% can be damaged (M), the usual choice.</summary>
	Medium = 1,

	/// <summary>About 25% can be damaged (Q).</summary>
	Quartile = 2,

	/// <summary>About 30% can be damaged (H), for labels that get scuffed.</summary>
	High = 3,
}
