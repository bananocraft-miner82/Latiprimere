using Latiprimere.Designer.Printing;

namespace Latiprimere.Designer.Tests.Fakes;

/// <summary>
/// Printing without a dialog, which keeps what it is asked to print.
/// </summary>
internal sealed class FakeDocumentPrinting : IDocumentPrinting
{
	/// <summary>Gets what was printed: the PDF, its paper and the job's name.</summary>
	public List<(byte[] Pdf, MediaSize Paper, string JobName)> Printed { get; } = [];

	/// <inheritdoc/>
	public Task PrintAsync(byte[] pdf, MediaSize paper, string jobName)
	{
		this.Printed.Add((pdf, paper, jobName));

		return Task.CompletedTask;
	}
}
