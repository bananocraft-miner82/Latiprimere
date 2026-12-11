namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// A name and value that telemetry carried: a span's or event's tag, a measurement's, or a health check's data.
/// </summary>
/// <param name="Key">The name, such as <c>latiprimere.job.id</c>.</param>
/// <param name="Value">The value, as text.</param>
internal sealed record TelemetryTag(string Key, string Value)
{
	/// <summary>
	/// Gives the tags as one line, to show or copy.
	/// </summary>
	/// <param name="tags">The tags.</param>
	/// <returns>The text, such as <c>latiprimere.print_system=IPP, error.type=…</c>.</returns>
	public static string Join(IEnumerable<TelemetryTag> tags)
	{
		ArgumentNullException.ThrowIfNull(tags);

		return string.Join(", ", tags.Select(tag => $"{tag.Key}={tag.Value}"));
	}
}
