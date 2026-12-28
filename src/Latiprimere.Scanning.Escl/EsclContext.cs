using Microsoft.Extensions.Logging;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// What a scan system's scanners and scans share.
/// </summary>
internal sealed record EsclContext
{
	/// <summary>Gets the client requests go through.</summary>
	public required EsclClient Client { get; init; }

	/// <summary>Gets where to log.</summary>
	public required ILogger Logger { get; init; }

	/// <summary>Gets the clock.</summary>
	public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
