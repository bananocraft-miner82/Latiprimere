namespace Latiprimere;

/// <summary>
/// The name Latiprimere's traces and metrics are emitted under, through <c>System.Diagnostics</c>, for OpenTelemetry
/// or any other listener.
/// </summary>
/// <remarks>
/// <para>
/// Every Latiprimere package emits under this one name: its <see cref="System.Diagnostics.ActivitySource"/> for
/// spans, and its <see cref="System.Diagnostics.Metrics.Meter"/> for metrics. With OpenTelemetry, listen to both:
/// </para>
/// <code>
/// builder.Services.AddOpenTelemetry()
///     .WithTracing(tracing => tracing.AddSource(LatiprimereTelemetry.Name))
///     .WithMetrics(metrics => metrics.AddMeter(LatiprimereTelemetry.Name));
/// </code>
/// <para>
/// Spans cover what an application asks of the catalog and its printers: listing printers, finding one, reading
/// capabilities, submitting a job and cancelling one. Metrics count jobs submitted, failed and finished, print systems
/// skipped, and jobs sent again to a busy printer. Nothing is emitted until something listens, and a document, a
/// job's name, a password or credentials are never recorded.
/// </para>
/// </remarks>
public static class LatiprimereTelemetry
{
	/// <summary>
	/// The name of Latiprimere's <see cref="System.Diagnostics.ActivitySource"/> and
	/// <see cref="System.Diagnostics.Metrics.Meter"/>: <c>Latiprimere</c>.
	/// </summary>
	public static readonly string Name = "Latiprimere";
}
