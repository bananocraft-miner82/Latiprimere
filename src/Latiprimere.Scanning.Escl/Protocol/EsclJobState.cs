namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// Enumerates how far a scan is, as the scanner's status says.
/// </summary>
internal enum EsclJobState
{
	/// <summary>Still going on, or in a state that isn't known to be an end.</summary>
	Active = 0,

	/// <summary>Every page was scanned.</summary>
	Completed = 1,

	/// <summary>Someone stopped it.</summary>
	Canceled = 2,

	/// <summary>The scanner gave up on it.</summary>
	Aborted = 3
}
