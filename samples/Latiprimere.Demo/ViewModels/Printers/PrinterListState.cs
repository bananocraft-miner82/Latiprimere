namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// Where reading the printer list has got to.
/// </summary>
internal enum PrinterListState
{
	/// <summary>Not read yet, or being read.</summary>
	Loading = 0,

	/// <summary>Read, with at least one printer.</summary>
	Loaded = 1,

	/// <summary>Read, and no print system has a printer.</summary>
	Empty = 2,

	/// <summary>No print system can work here, or every one is turned off.</summary>
	NoPrintSystem = 3,

	/// <summary>Reading it failed.</summary>
	Failed = 4,
}
