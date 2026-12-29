using Latiprimere.Demo.Presentation;
using Latiprimere.Dialogs.Avalonia;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A print dialog that answers as told, recording what it was shown with.
/// </summary>
internal sealed class FakePrintDialogs : IPrintDialogs
{
	/// <summary>Gets or sets the job the user prints, or null when the user cancels.</summary>
	public IPrintJob? Job { get; set; }

	/// <summary>Gets the printer and the job's name each time it was shown.</summary>
	public List<(string PrinterId, string JobName)> Shown { get; } = [];

	/// <inheritdoc/>
	public Task<IPrintJob?> PrintAsync(PrintSource source, string printerId, string jobName)
	{
		ArgumentNullException.ThrowIfNull(source);
		this.Shown.Add((printerId, jobName));

		return Task.FromResult(this.Job);
	}
}
