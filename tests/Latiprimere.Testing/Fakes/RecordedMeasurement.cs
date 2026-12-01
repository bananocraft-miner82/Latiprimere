namespace Latiprimere.Testing.Fakes;

/// <summary>
/// One measurement <see cref="TelemetryRecorder"/> heard.
/// </summary>
public sealed record RecordedMeasurement
{
	/// <summary>Gets the instrument's name, such as <c>latiprimere.job.submit.duration</c>.</summary>
	public required string Instrument { get; init; }

	/// <summary>Gets the value.</summary>
	public required double Value { get; init; }

	/// <summary>Gets its tags.</summary>
	public required IReadOnlyDictionary<string, object?> Tags { get; init; }
}
