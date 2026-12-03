using Latiprimere.Demo.Diagnostics;
using Xunit;

namespace Latiprimere.Demo.Tests.Diagnostics;

public sealed class CappedLogTests
{
	[Fact]
	public void GivenMoreEntriesThanItKeepsWhenReadThenGivesTheNewestAndCountsTheDropped()
	{
		// Arrange
		CappedLog<string> log = new CappedLog<string>(3);

		// Act
		foreach (string entry in new[] { "a", "b", "c", "d", "e" })
		{
			log.Add(entry);
		}

		CappedLogRead<string> read = log.ReadAfter(0);

		// Assert
		Assert.Equal(["c", "d", "e"], read.Entries);
		Assert.Equal(2, read.Dropped);
		Assert.Equal(5, read.LastSequence);
	}

	[Fact]
	public void GivenEntriesReadWhenMoreAreAddedThenReadsOnlyTheNewOnes()
	{
		// Arrange
		CappedLog<string> log = new CappedLog<string>(10);

		log.Add("a");
		log.Add("b");

		CappedLogRead<string> first = log.ReadAfter(0);

		// Act
		log.Add("c");

		CappedLogRead<string> second = log.ReadAfter(first.LastSequence);
		CappedLogRead<string> third = log.ReadAfter(second.LastSequence);

		// Assert
		Assert.Equal(["c"], second.Entries);
		Assert.Empty(third.Entries);
		Assert.Equal(second.LastSequence, third.LastSequence);
	}

	[Fact]
	public void GivenEntriesDroppedWhenClearedThenForgetsThemAndTheCountButKeepsNumbering()
	{
		// Arrange
		CappedLog<string> log = new CappedLog<string>(1);

		log.Add("a");
		log.Add("b");

		CappedLogRead<string> before = log.ReadAfter(0);

		// Act
		log.Clear();
		log.Add("c");

		CappedLogRead<string> after = log.ReadAfter(before.LastSequence);

		// Assert
		Assert.Equal(["c"], after.Entries);
		Assert.Equal(0, after.Dropped);
		Assert.Equal(3, after.LastSequence);
	}
}
