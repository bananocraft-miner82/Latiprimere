namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Undo and redo (ADR 0081, D5): the documents before each edit, with what was chosen in each, up to 200 steps. As
/// the documents are immutable and an edit shares the branches it didn't change, each step costs little.
/// </summary>
internal sealed class EditHistory
{
	/// <summary>The most steps kept; the oldest goes when another comes.</summary>
	public const int MaxSteps = 200;

	/// <summary>The states before each edit, the latest last.</summary>
	private readonly LinkedList<EditResult> undo = new LinkedList<EditResult>();

	/// <summary>The states undone, the latest undone last.</summary>
	private readonly Stack<EditResult> redo = new Stack<EditResult>();

	/// <summary>Gets a value indicating whether there's an edit to undo.</summary>
	public bool CanUndo
	{
		get
		{
			return this.undo.Count > 0;
		}
	}

	/// <summary>Gets a value indicating whether there's an undone edit to make again.</summary>
	public bool CanRedo
	{
		get
		{
			return this.redo.Count > 0;
		}
	}

	/// <summary>
	/// Records the state before an edit; the edits undone can't be made again after it.
	/// </summary>
	/// <param name="before">The document and what was chosen, before the edit.</param>
	public void Record(EditResult before)
	{
		ArgumentNullException.ThrowIfNull(before);

		this.undo.AddLast(before);
		this.redo.Clear();

		if (this.undo.Count > EditHistory.MaxSteps)
		{
			this.undo.RemoveFirst();
		}
	}

	/// <summary>
	/// Goes back a step.
	/// </summary>
	/// <param name="current">The state now, to go forward to again.</param>
	/// <returns>The state before the last edit.</returns>
	/// <exception cref="InvalidOperationException">There's nothing to undo.</exception>
	public EditResult Undo(EditResult current)
	{
		ArgumentNullException.ThrowIfNull(current);

		EditResult before = this.undo.Last?.Value ?? throw new InvalidOperationException("There's nothing to undo.");
		this.undo.RemoveLast();
		this.redo.Push(current);

		return before;
	}

	/// <summary>
	/// Goes forward a step undone.
	/// </summary>
	/// <param name="current">The state now, to go back to again.</param>
	/// <returns>The state after the edit undone last.</returns>
	/// <exception cref="InvalidOperationException">There's nothing to redo.</exception>
	public EditResult Redo(EditResult current)
	{
		ArgumentNullException.ThrowIfNull(current);

		if (this.redo.Count == 0)
		{
			throw new InvalidOperationException("There's nothing to redo.");
		}

		this.undo.AddLast(current);

		return this.redo.Pop();
	}

	/// <summary>
	/// Takes back the last step recorded, as when what was typed was undone again as it was typed.
	/// </summary>
	/// <returns>The state before it.</returns>
	/// <exception cref="InvalidOperationException">There's no step.</exception>
	public EditResult TakeBack()
	{
		EditResult before = this.undo.Last?.Value ?? throw new InvalidOperationException("There's nothing to take back.");
		this.undo.RemoveLast();

		return before;
	}

	/// <summary>
	/// Forgets every step, as when another document is opened.
	/// </summary>
	public void Clear()
	{
		this.undo.Clear();
		this.redo.Clear();
	}
}
