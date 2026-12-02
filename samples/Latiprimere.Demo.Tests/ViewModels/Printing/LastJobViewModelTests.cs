using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class LastJobViewModelTests
{
	[Fact]
	public async Task GivenAJobWhenItPrintsThenFollowsItUntilItEnds()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using LastJobViewModel last = new LastJobViewModel(job, "Invoice.pdf");

		last.Activate();

		// Act
		await job.StatusFeed.Writer.WriteAsync(job.Status(PrintJobState.Processing, pages: 1), TestContext.Current.CancellationToken);
		await job.StatusFeed.Writer.WriteAsync(job.Status(PrintJobState.Completed, pages: 3), TestContext.Current.CancellationToken);
		await last.ActivationTask.WaitAsync(TestPrinters.WaitLimit, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("42", last.JobId);
		Assert.Equal("Printed", last.StateText);
		Assert.Equal("3 pages printed", last.PagesText);
		Assert.True(last.IsFinished);
		Assert.False(last.CancelCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAJobPrintingWhenCancelledThenAsksThePrintSystemAndSaysSo()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using LastJobViewModel last = new LastJobViewModel(job, "Invoice.pdf");

		// Act
		await last.CancelCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(1, job.CancelCount);
		Assert.Equal("Cancelled.", last.CancelResult);
	}

	[Fact]
	public async Task GivenAJobThatHasFinishedWhenCancelledThenSaysItCouldNotBe()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42") { CancelAnswer = false };
		using LastJobViewModel last = new LastJobViewModel(job, "Invoice.pdf");

		// Act
		await last.CancelCommand.ExecuteAsync(null);

		// Assert
		Assert.Contains("couldn't be cancelled", last.CancelResult, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenTheTabClosedWhenTheJobIsFollowedThenStopsQuietly()
	{
		// Arrange
		FakePrintJob job = new FakePrintJob("42");
		using LastJobViewModel last = new LastJobViewModel(job, "Invoice.pdf");

		last.Activate();

		// Act
		last.Deactivate();
		await last.ActivationTask;

		// Assert
		Assert.Null(last.Error);
		Assert.False(last.IsFinished);
	}
}
