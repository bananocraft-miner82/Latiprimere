using Latiprimere.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Windows.Gdi;

/// <summary>
/// A rendered document to send to a printer through GDI.
/// </summary>
internal sealed record GdiPrintRequest : GdiJobSettings
{
	/// <summary>Gets where to log what happens as the job prints.</summary>
	public ILogger Logger { get; init; } = NullLogger.Instance;

	/// <summary>Gets the name shown in the print queue.</summary>
	public required string DocumentName { get; init; }

	/// <summary>Gets a file to print to instead of the printer's port, or <see langword="null"/>.</summary>
	public string? OutputFile { get; init; }

	/// <summary>Gets the document to render.</summary>
	public required IRasterDocument Document { get; init; }

	/// <summary>Gets the zero-based pages to print, in order (ADR 0056).</summary>
	public required IReadOnlyList<int> Pages { get; init; }
}
