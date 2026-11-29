using Xunit;

namespace Latiprimere.Rendering.Pdfium.Tests;

public sealed class PdfiumMemoryBudgetTests
{
	[Fact]
	public void GivenReservationsUpToTheLimitWhenReservedThenTheyAreHeldAndOneMoreByteIsRefused()
	{
		// Arrange
		PdfiumMemoryBudget budget = new PdfiumMemoryBudget(100);

		// Act
		bool first = budget.TryReserve(60);
		bool second = budget.TryReserve(40);
		bool third = budget.TryReserve(1);

		// Assert — the refused byte isn't counted
		Assert.True(first);
		Assert.True(second);
		Assert.False(third);
		Assert.Equal(100, budget.Held);
	}

	[Fact]
	public void GivenAReservationReleasedWhenReservedAgainThenItFits()
	{
		// Arrange
		PdfiumMemoryBudget budget = new PdfiumMemoryBudget(100);
		_ = budget.TryReserve(100);

		// Act
		budget.Release(100);
		bool again = budget.TryReserve(100);

		// Assert
		Assert.True(again);
	}

	[Fact]
	public void GivenAReservationNearTheLargestValueWhenReservedThenItIsRefusedWithoutOverflowing()
	{
		// Arrange — reserving long.MaxValue on top of what is held would overflow a plain sum
		PdfiumMemoryBudget budget = new PdfiumMemoryBudget(long.MaxValue);
		_ = budget.TryReserve(10);

		// Act
		bool reserved = budget.TryReserve(long.MaxValue);

		// Assert
		Assert.False(reserved);
		Assert.Equal(10, budget.Held);
	}

	[Fact]
	public void GivenManyThreadsReservingWhenAllHaveFinishedThenNoMoreThanTheLimitWasReserved()
	{
		// Arrange — 1,000 reservations of 1 byte race for 100
		PdfiumMemoryBudget budget = new PdfiumMemoryBudget(100);
		int granted = 0;

		// Act
		Parallel.For(0, 1000, _ =>
		{
			if (budget.TryReserve(1))
			{
				Interlocked.Increment(ref granted);
			}
		});

		// Assert
		Assert.Equal(100, granted);
		Assert.Equal(100, budget.Held);
	}

	[Theory]
	[InlineData(0L)]
	[InlineData(-1L)]
	public void GivenLimitThatIsntPositiveWhenMadeThenThrowsArgumentOutOfRangeException(long limit)
	{
		// Arrange — limit provided by InlineData above

		// Act
		Func<PdfiumMemoryBudget> create = () => new PdfiumMemoryBudget(limit);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(create);
	}
}
