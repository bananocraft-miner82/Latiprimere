namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// Latiprimere's instruments and what they have measured, at one moment.
/// </summary>
/// <param name="Version">Changes whenever anything below does, so a page can tell whether to read again.</param>
/// <param name="Instruments">The instruments published, in the order they were.</param>
/// <param name="Series">What each has measured, for each set of tags, in the order first measured.</param>
internal sealed record MetricsSnapshot(long Version, IReadOnlyList<MetricInstrument> Instruments, IReadOnlyList<MetricSeries> Series);
