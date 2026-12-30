using Latiprimere.Dialogs.Avalonia;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Latiprimere's print dialog, so the view models are tested without a window.
/// </summary>
internal interface IPrintDialogs
{
	/// <summary>
	/// Shows the dialog, which prints when the user asks.
	/// </summary>
	/// <param name="source">The document.</param>
	/// <param name="printerId">The printer to start from.</param>
	/// <param name="jobName">The job's name.</param>
	/// <returns>The job, or null if the user cancelled.</returns>
	Task<IPrintJob?> PrintAsync(PrintSource source, string printerId, string jobName);
}
