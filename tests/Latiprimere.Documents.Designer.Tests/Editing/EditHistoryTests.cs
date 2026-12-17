using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Undo and redo (ADR 0081, D5): earlier documents with what was chosen in each, up to 200 steps.
/// </summary>
public sealed class EditHistoryTests
{
	[Fact]
	public void GivenTwoEditsWhenUndoneAndRedoneThenEachStateComesBackInTurn()
	{
		// Arrange
		EditHistory history = new EditHistory();
		EditResult first = new EditResult(SampleDocuments.Containers(), OutlineTarget.Document);
		EditResult second = first with { Document = first.Document with { Title = "Second" } };
		EditResult third = first with { Document = first.Document with { Title = "Third" } };
		history.Record(first);
		history.Record(second);

		// Act
		EditResult undone = history.Undo(third);
		EditResult undoneAgain = history.Undo(undone);
		EditResult redone = history.Redo(undoneAgain);

		// Assert
		Assert.Same(second, undone);
		Assert.Same(first, undoneAgain);
		Assert.Same(second, redone);
		Assert.True(history.CanUndo);
		Assert.True(history.CanRedo);
	}

	[Fact]
	public void GivenAnUndoneEditWhenAnotherIsMadeThenItCantBeRedone()
	{
		// Arrange
		EditHistory history = new EditHistory();
		EditResult state = new EditResult(SampleDocuments.Containers(), OutlineTarget.Document);
		history.Record(state);
		_ = history.Undo(state);

		// Act
		history.Record(state);

		// Assert
		Assert.False(history.CanRedo);
		Assert.Throws<InvalidOperationException>(() => history.Redo(state));
	}

	[Fact]
	public void GivenMoreEditsThanItKeepsWhenUndoneThenTheOldestAreGone()
	{
		// Arrange
		EditHistory history = new EditHistory();
		EditResult state = new EditResult(SampleDocuments.Containers(), OutlineTarget.Document);

		for (int i = 0; i < EditHistory.MaxSteps + 50; i++)
		{
			history.Record(state);
		}

		// Act
		int undone = 0;

		while (history.CanUndo)
		{
			_ = history.Undo(state);
			undone++;
		}

		// Assert
		Assert.Equal(EditHistory.MaxSteps, undone);
	}
}
