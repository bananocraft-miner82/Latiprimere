namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// Something a span recorded happening during it, such as an exception by its type, a print system skipped, or a job
/// sent again to a busy printer.
/// </summary>
/// <param name="Name">The event's name, such as <c>latiprimere.print_system.skipped</c>.</param>
/// <param name="Time">When it happened.</param>
/// <param name="Tags">Its tags.</param>
internal sealed record SpanEventRecord(string Name, DateTimeOffset Time, IReadOnlyList<TelemetryTag> Tags)
{
	/// <summary>Gets the event as one line: its time, name and tags.</summary>
	public string Text
	{
		get
		{
			return this.Tags.Count == 0
				? $"{DiagnosticsText.FormatTime(this.Time)} {this.Name}"
				: $"{DiagnosticsText.FormatTime(this.Time)} {this.Name} ({TelemetryTag.Join(this.Tags)})";
		}
	}
}
