using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

public sealed class PdfPrintJobTests
{
	/// <summary>The file saved.</summary>
	private readonly SavedPdf saved = new SavedPdf { FileName = "Invoice.pdf", LocalPath = "/home/me/Invoice.pdf" };

	[Fact]
	public async Task GivenASavedPdfWhenFollowedThenItsJobHasAlreadyEnded()
	{
		// Arrange
		IPrintJob job = new PdfPrintJob(this.saved);
		List<PrintJobStatus> seen = [];

		// Act
		await foreach (PrintJobStatus status in job.WatchStatusAsync(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken))
		{
			seen.Add(status);
		}

		bool isCancelled = await job.CancelAsync(TestContext.Current.CancellationToken);

		// Assert
		PrintJobStatus only = Assert.Single(seen);
		Assert.Equal((job.Id, PrintJobState.Completed, DialogStrings.FormatSavedAs("Invoice.pdf")), (only.JobId, only.State, only.StateMessage));
		Assert.False(isCancelled);
	}

	[Fact]
	public void GivenASavedPdfWhenAskedForItsFileThenItIsGivenAndIsNotInTheIds()
	{
		// Arrange
		IPrintJob job = new PdfPrintJob(this.saved);
		PdfPrintJob other = new PdfPrintJob(this.saved);

		// Act
		SavedPdf? file = job.GetFeature<SavedPdf>();

		// Assert — an app may keep its jobs by ID, and log it
		Assert.Same(this.saved, file);
		Assert.Same(job, job.GetFeature<IPrintJob>());
		Assert.Null(job.GetFeature<IPrinter>());
		Assert.NotEqual(job.Id, other.Id);
		Assert.DoesNotContain("Invoice", job.Id + job.PrinterId, StringComparison.Ordinal);
	}
}
