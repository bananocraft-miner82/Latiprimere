namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// What kind of instrument a metric comes from, which decides how the Diagnostics page sums it up.
/// </summary>
internal enum InstrumentKind
{
	/// <summary>A counter: its total.</summary>
	Counter,

	/// <summary>A histogram: how many were measured, the latest, the average and the largest.</summary>
	Histogram,

	/// <summary>Any other kind: the same as a histogram.</summary>
	Other,
}
