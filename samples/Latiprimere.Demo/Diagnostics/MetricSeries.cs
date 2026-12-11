namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// What an instrument has measured with one set of tags, summed up.
/// </summary>
/// <param name="Instrument">The instrument.</param>
/// <param name="Tags">The tags, by name.</param>
/// <param name="Count">How many measurements there were.</param>
/// <param name="Sum">Their sum: a counter's total.</param>
/// <param name="Last">The latest.</param>
/// <param name="Max">The largest.</param>
internal sealed record MetricSeries(MetricInstrument Instrument, IReadOnlyList<TelemetryTag> Tags, long Count, double Sum, double Last, double Max)
{
	/// <summary>Gets the average, or 0 when nothing was measured.</summary>
	public double Average
	{
		get
		{
			return this.Count == 0 ? 0 : this.Sum / this.Count;
		}
	}
}
