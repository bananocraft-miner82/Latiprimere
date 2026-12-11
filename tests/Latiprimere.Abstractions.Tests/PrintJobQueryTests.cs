using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// Which jobs a listing gives, and the default for a printer that can't list them (ADR 0070).
/// </summary>
public sealed class PrintJobQueryTests
{
	[Fact]
	public void GivenDefaultQueryWhenReadThenListsEveryUsersUnfinishedJobsUpToOneHundred()
	{
		// Arrange
		PrintJobQuery query = PrintJobQuery.Default;

		// Act
		bool includesFinished = query.IncludeFinished;

		// Assert
		Assert.False(includesFinished);
		Assert.False(query.OnlyOwnJobs);
		Assert.Equal(100, query.Limit);
		Assert.Equal(PrintJobQuery.DefaultLimit, query.Limit);
		Assert.Equal(1000, PrintJobQuery.MaximumLimit);
		Assert.Equal(new PrintJobQuery(), query);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(1000)]
	public void GivenLimitWithinRangeWhenInitialisedThenKeepsIt(int limit)
	{
		// Act
		PrintJobQuery query = new PrintJobQuery { Limit = limit };

		// Assert
		Assert.Equal(limit, query.Limit);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(1001)]
	public void GivenLimitOutOfRangeWhenInitialisedThenThrowsArgumentOutOfRangeException(int limit)
	{
		// Act
		Func<PrintJobQuery> create = () => new PrintJobQuery { Limit = limit };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintJobQuery.Limit), exception.ParamName);
	}

	[Fact]
	public void GivenLimitOutOfRangeWhenCopiedWithThenThrowsToo()
	{
		// Act
		Func<PrintJobQuery> copy = () => PrintJobQuery.Default with { Limit = 0 };

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(copy);
	}

	[Fact]
	public async Task GivenAPrinterWrittenForAnEarlierVersionWhenJobsListedThenThrowsNotSupportedNamingIt()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();

		// Act
		Func<Task> list = () => printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(list);
		Assert.Contains("'own:office'", exception.Message, StringComparison.Ordinal);
		Assert.Contains("list its jobs", exception.Message, StringComparison.Ordinal);
	}
}
