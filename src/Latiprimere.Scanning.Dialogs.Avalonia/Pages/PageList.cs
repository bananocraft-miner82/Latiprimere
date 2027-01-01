using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// The pages scanned so far, and what the user can do with the one chosen: delete it, turn it, and move it earlier or
/// later (ADR 0099, D3). The odd or the even ones can be turned together (ADR 0104).
/// </summary>
/// <remarks>Used from the UI thread.</remarks>
internal sealed partial class PageList : ObservableObject
{
	/// <summary>The pages.</summary>
	private readonly ObservableCollection<PageItem> items = [];

	/// <summary>The page chosen.</summary>
	private PageItem? selected;

	/// <summary>
	/// Initialises a new instance of the <see cref="PageList"/> class, without pages.
	/// </summary>
	public PageList()
	{
		this.Items = new ReadOnlyObservableCollection<PageItem>(this.items);
	}

	/// <summary>Occurs when the user has moved or deleted a page.</summary>
	public event EventHandler? Rearranged;

	/// <summary>Gets the pages, in order.</summary>
	public ReadOnlyObservableCollection<PageItem> Items { get; }

	/// <summary>Gets how many bytes the pages take together.</summary>
	public long TotalBytes { get; private set; }

	/// <summary>Gets or sets a value indicating whether pages can't be moved or deleted for now, as the backs of the fronts
	/// among them are still to come.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(DeleteCommand), nameof(MoveEarlierCommand), nameof(MoveLaterCommand))]
	public partial bool IsLocked { get; set; }

	/// <summary>Gets or sets a value indicating whether nothing can be done with the pages for now, not even choosing another,
	/// as one is being adjusted or they are being made for the app.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(DeleteCommand), nameof(MoveEarlierCommand), nameof(MoveLaterCommand))]
	[NotifyCanExecuteChangedFor(nameof(TurnLeftCommand), nameof(TurnRightCommand))]
	public partial bool IsFrozen { get; set; }

	/// <summary>
	/// Gets or sets the page chosen, or <see langword="null"/> without pages. A list may set <see langword="null"/> while a
	/// page is moved or deleted, which changes nothing.
	/// </summary>
	public PageItem? Selected
	{
		get
		{
			return this.selected;
		}

		set
		{
			if (value is not null && !this.IsFrozen && this.items.Contains(value) && !ReferenceEquals(value, this.selected))
			{
				this.Select(value);
			}
		}
	}

	/// <summary>Gets a value indicating whether the odd or the even pages can be turned. Not while the backs of the fronts
	/// among them are still to come, as those get other numbers then (ADR 0104, D5).</summary>
	public bool CanTurnSome
	{
		get
		{
			return this.items.Count > 1 && this.CanRearrange();
		}
	}

	/// <summary>
	/// Chooses the page after the one there is, or before it. At either end that changes nothing.
	/// </summary>
	/// <param name="isLater">Whether to choose the one after it.</param>
	public void ChooseBeside(bool isLater)
	{
		if (this.selected is PageItem page
			  && this.items.ElementAtOrDefault(this.items.IndexOf(page) + (isLater ? 1 : -1)) is PageItem beside)
		{
			this.Selected = beside;
		}
	}

	/// <summary>
	/// Adds a page after the others.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="isSelected">Whether to choose it too. The first page of all is always chosen.</param>
	public void Add(PageItem page, bool isSelected)
	{
		ArgumentNullException.ThrowIfNull(page);

		this.items.Add(page);
		this.Renumber();
		this.TotalBytes += page.Jpeg.Length;

		if (isSelected || this.selected is null)
		{
			this.Select(page);
		}
		else
		{
			// Choosing the same page again would scroll the list back to it, while the user looks at another
			this.MoveLaterCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>
	/// Moves a page, as by dragging it, unless they are locked.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="index">Its new place, from 0; one past either end is taken as that end.</param>
	public void Move(PageItem page, int index)
	{
		int from = this.items.IndexOf(page);
		int to = Math.Clamp(index, 0, Math.Max(this.items.Count - 1, 0));

		if (!this.CanRearrange() || from < 0 || from == to)
		{
			return;
		}

		this.items.Move(from, to);
		this.Renumber();

		// A list lets go of a page as it moves
		this.Select(page);
		this.Rearranged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Puts pages that follow each other in another order.
	/// </summary>
	/// <param name="order">Those pages, in their new order.</param>
	/// <param name="chosen">The page to choose, or <see langword="null"/> to keep the one there is.</param>
	public void Arrange(IReadOnlyList<PageItem> order, PageItem? chosen)
	{
		ArgumentNullException.ThrowIfNull(order);

		PageItem? selected = chosen ?? this.selected;
		int start = order.Count == 0 ? 0 : order.Min(this.items.IndexOf);

		for (int index = 0; index < order.Count; index++)
		{
			int from = this.items.IndexOf(order[index]);

			if (from != start + index)
			{
				this.items.Move(from, start + index);
			}
		}

		this.Renumber();
		this.Select(selected);
	}

	/// <summary>
	/// Takes pages away, as they are to be replaced.
	/// </summary>
	/// <param name="pages">The pages.</param>
	public void Remove(IReadOnlyList<PageItem> pages)
	{
		ArgumentNullException.ThrowIfNull(pages);

		foreach (PageItem page in pages)
		{
			if (this.items.Remove(page))
			{
				this.TotalBytes -= page.Jpeg.Length;
			}
		}

		this.Renumber();

		if (this.selected is PageItem chosen && !this.items.Contains(chosen))
		{
			this.Select(this.items.LastOrDefault());
		}
	}

	/// <summary>
	/// Turns the odd or the even pages a quarter further than each is now, by their numbers at this moment.
	/// </summary>
	/// <param name="isOdd">Whether the odd ones, rather than the even ones.</param>
	/// <param name="isClockwise">Whether to the right, rather than to the left.</param>
	/// <returns>How many were turned.</returns>
	public int TurnSome(bool isOdd, bool isClockwise)
	{
		if (!this.CanTurnSome)
		{
			return 0;
		}

		PageItem[] pages = [.. this.items.Where(page => int.IsOddInteger(page.Number) == isOdd)];

		foreach (PageItem page in pages)
		{
			page.Turn(isClockwise);
		}

		return pages.Length;
	}

	/// <summary>
	/// Lets go of every page.
	/// </summary>
	public void Clear()
	{
		this.items.Clear();
		this.TotalBytes = 0;
		this.Select(null);
	}

	/// <summary>
	/// Deletes the page chosen, and chooses the one after it, or the last.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanDelete))]
	private void Delete()
	{
		if (this.selected is not PageItem page)
		{
			return;
		}

		int index = this.items.IndexOf(page);
		this.items.RemoveAt(index);
		this.TotalBytes -= page.Jpeg.Length;
		this.Renumber();
		this.Select(this.items.ElementAtOrDefault(index) ?? this.items.LastOrDefault());
		this.Rearranged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Turns the page chosen a quarter to the left.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanTurn))]
	private void TurnLeft()
	{
		this.selected?.Turn(isClockwise: false);
	}

	/// <summary>
	/// Turns the page chosen a quarter to the right.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanTurn))]
	private void TurnRight()
	{
		this.selected?.Turn(isClockwise: true);
	}

	/// <summary>
	/// Moves the page chosen one place earlier.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanMoveEarlier))]
	private void MoveEarlier()
	{
		this.MoveSelected(-1);
	}

	/// <summary>
	/// Moves the page chosen one place later.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanMoveLater))]
	private void MoveLater()
	{
		this.MoveSelected(1);
	}

	/// <summary>
	/// Says whether pages can be moved and deleted.
	/// </summary>
	/// <returns>Whether they can.</returns>
	private bool CanRearrange()
	{
		return !this.IsLocked && !this.IsFrozen;
	}

	/// <summary>
	/// Says whether there is a page to turn.
	/// </summary>
	/// <returns>Whether there is, and it can be.</returns>
	private bool CanTurn()
	{
		return !this.IsFrozen && this.selected is not null;
	}

	/// <summary>
	/// Says whether there is a page to delete.
	/// </summary>
	/// <returns>Whether there is, and it can go.</returns>
	private bool CanDelete()
	{
		return this.CanRearrange() && this.selected is not null;
	}

	/// <summary>
	/// Says whether there is a page before the one chosen.
	/// </summary>
	/// <returns>Whether there is, and the page can be moved.</returns>
	private bool CanMoveEarlier()
	{
		return this.CanRearrange() && this.selected is { Number: > 1 };
	}

	/// <summary>
	/// Says whether there is a page after the one chosen.
	/// </summary>
	/// <returns>Whether there is, and the page can be moved.</returns>
	private bool CanMoveLater()
	{
		return this.CanRearrange() && this.selected is PageItem page && page.Number < this.items.Count;
	}

	/// <summary>
	/// Moves the page chosen.
	/// </summary>
	/// <param name="places">How many places later, or earlier if negative.</param>
	private void MoveSelected(int places)
	{
		if (this.selected is PageItem page)
		{
			this.Move(page, this.items.IndexOf(page) + places);
		}
	}

	/// <summary>
	/// Numbers the pages as they now are.
	/// </summary>
	private void Renumber()
	{
		for (int index = 0; index < this.items.Count; index++)
		{
			this.items[index].Place(index + 1, this.items.Count);
		}
	}

	/// <summary>
	/// Chooses a page, and says so even when it is the same: a list forgets it, and what can be done with it may have
	/// changed.
	/// </summary>
	/// <param name="page">The page, or <see langword="null"/> for none.</param>
	private void Select(PageItem? page)
	{
		this.selected = page;
		this.OnPropertyChanged(nameof(this.Selected));
		this.DeleteCommand.NotifyCanExecuteChanged();
		this.TurnLeftCommand.NotifyCanExecuteChanged();
		this.TurnRightCommand.NotifyCanExecuteChanged();
		this.MoveEarlierCommand.NotifyCanExecuteChanged();
		this.MoveLaterCommand.NotifyCanExecuteChanged();
	}
}
