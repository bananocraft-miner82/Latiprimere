namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// One of Latiprimere's instruments, as its meter published it.
/// </summary>
/// <param name="Name">Its name, such as <c>latiprimere.job.submit.duration</c>.</param>
/// <param name="Unit">Its unit, such as <c>s</c> or <c>{job}</c>, or null.</param>
/// <param name="Description">What it measures, in the library's words, or null.</param>
/// <param name="Kind">What kind of instrument it is.</param>
internal sealed record MetricInstrument(string Name, string? Unit, string? Description, InstrumentKind Kind);
