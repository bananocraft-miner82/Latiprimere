namespace Latiprimere;

/// <summary>
/// What is wrong with pages typed by a person (<see cref="PageRangeText.Read"/>).
/// </summary>
internal enum PageRangeFault
{
	/// <summary>Nothing.</summary>
	None,

	/// <summary>A part isn't a page or a range of pages.</summary>
	Invalid,

	/// <summary>A part starts at or before the end of the one before it, which printers don't take.</summary>
	OutOfOrder
}
