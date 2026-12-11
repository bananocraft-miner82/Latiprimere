namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// How a span ended, as the Diagnostics page shows it.
/// </summary>
internal enum SpanOutcome
{
	/// <summary>It ended without a failure.</summary>
	Succeeded,

	/// <summary>It failed: its status is an error, with the kind of failure in <c>error.type</c>.</summary>
	Failed,

	/// <summary>The caller cancelled it, which isn't a failure (<c>latiprimere.caller_canceled</c>).</summary>
	CanceledByCaller,
}
