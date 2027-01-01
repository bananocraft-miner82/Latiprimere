namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// Enumerates how far scanning both sides has come with a feeder that does one at a time (ADR 0102): what the next scan
/// is for.
/// </summary>
internal enum TwoPassStep
{
	/// <summary>Nothing is being scanned in two passes.</summary>
	None = 0,

	/// <summary>The fronts are being scanned, or a scan of them ended early.</summary>
	Fronts = 1,

	/// <summary>The fronts are there, and the backs are wanted.</summary>
	Backs = 2,

	/// <summary>Some backs are there, and the scan of them ended early.</summary>
	RestOfBacks = 3,

	/// <summary>There are fewer backs than fronts, so nothing was put in order.</summary>
	BacksAgain = 4,

	/// <summary>There are fewer fronts than backs, so nothing was put in order. Scanning only the backs again seldom
	/// helps.</summary>
	BothAgain = 5,

	/// <summary>Each back is behind its front, and the backs can still be reversed or turned.</summary>
	InOrder = 6
}
