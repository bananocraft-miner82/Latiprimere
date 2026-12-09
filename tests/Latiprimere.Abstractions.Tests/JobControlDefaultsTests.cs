using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// Holding, releasing, restarting and reordering jobs: the options, and the defaults for a job of an application's
/// own (ADR 0077).
/// </summary>
public sealed class JobControlDefaultsTests
{
	[Fact]
	public void GivenDefaultOptionsWhenReadThenTheJobIsNeitherHeldNorGivenAPriority()
	{
		// Arrange
		PrintOptions options = PrintOptions.Default;

		// Act
		bool hold = options.Hold;

		// Assert
		Assert.False(hold);
		Assert.Null(options.Priority);
		Assert.Equal(1, PrintOptions.MinimumPriority);
		Assert.Equal(100, PrintOptions.MaximumPriority);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(50)]
	[InlineData(100)]
	public void GivenPriorityWithinRangeWhenInitialisedThenKeepsIt(int priority)
	{
		// Act
		PrintOptions options = new PrintOptions { Priority = priority };

		// Assert
		Assert.Equal(priority, options.Priority);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(101)]
	public void GivenPriorityOutOfRangeWhenInitialisedThenThrowsArgumentOutOfRangeException(int priority)
	{
		// Act
		Func<PrintOptions> create = () => new PrintOptions { Priority = priority };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintOptions.Priority), exception.ParamName);
	}

	[Fact]
	public void GivenOptionsWithPriorityWhenCopiedWithoutOneThenItIsCleared()
	{
		// Arrange
		PrintOptions options = new PrintOptions { Priority = 80, Hold = true };

		// Act
		PrintOptions copy = options with { Priority = null };

		// Assert
		Assert.Null(copy.Priority);
		Assert.True(copy.Hold);
	}

	[Fact]
	public async Task GivenJobOfYourOwnWhenEachOperationThenThrowsNotSupportedNamingTheJobAndPrinter()
	{
		// Arrange
		IPrintJob job = new MinimalPrintJob();

		// Act
		Func<Task>[] operations =
		[
			() => job.HoldAsync(TestContext.Current.CancellationToken),
			() => job.ReleaseAsync(TestContext.Current.CancellationToken),
			() => job.RestartAsync(TestContext.Current.CancellationToken),
			() => job.SetPriorityAsync(80, TestContext.Current.CancellationToken)
		];

		// Assert
		foreach (Func<Task> operation in operations)
		{
			NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(operation);
			Assert.Contains("7", exception.Message, StringComparison.Ordinal);
			Assert.Contains("own:office", exception.Message, StringComparison.Ordinal);
		}
	}

	[Fact]
	public async Task GivenJobOfYourOwnWhenSetPriorityOutOfRangeThenTheRangeIsCheckedFirst()
	{
		// Arrange
		IPrintJob job = new MinimalPrintJob();

		// Act
		Func<Task> setPriority = () => job.SetPriorityAsync(0, TestContext.Current.CancellationToken);

		// Assert
		ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(setPriority);
		Assert.Equal("priority", exception.ParamName);
	}

	[Fact]
	public void GivenNewCapabilitiesWhenReadThenHoldingPriorityAndRestartingAreUnknown()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		bool? holds = capabilities.SupportsHoldingJobs;

		// Assert
		Assert.Null(holds);
		Assert.Null(capabilities.SupportsJobPriority);
		Assert.Null(capabilities.SupportsRestartingJobs);
	}
}
