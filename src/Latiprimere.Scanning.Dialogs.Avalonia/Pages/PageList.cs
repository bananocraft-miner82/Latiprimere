using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// The pages scanned so far, and what the user can do with the one chosen: delete it, turn it, and move it earlier or
/// later (ADR 0099, D3).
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

	/// <summary>Gets the pages, in order.</summary>
	public ReadOnlyObservableCollection<PageItem> Items { get; }

	/// <summary>Gets how many bytes the pages take together.</summary>
	public long TotalBytes { get; private set; }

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
			if (value is not null && this.items.Contains(value) && !ReferenceEquals(value, this.selected))
			{
				this.Select(value);
			}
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
	/// Moves a page, as by dragging it.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="index">Its new place, from 0; one past either end is taken as that end.</param>
	public void Move(PageItem page, int index)
	{
		int from = this.items.IndexOf(page);
		int to = Math.Clamp(index, 0, Math.Max(this.items.Count - 1, 0));

		if (from < 0 || from == to)
		{
			return;
		}

		this.items.Move(from, to);
		this.Renumber();

		// A list lets go of a page as it moves
		this.Select(page);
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
	[RelayCommand(CanExecute = nameof(HasSelected))]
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
	}

	/// <summary>
	/// Turns the page chosen a quarter to the left.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasSelected))]
	private void TurnLeft()
	{
		this.selected?.Turn(isClockwise: false);
	}

	/// <summary>
	/// Turns the page chosen a quarter to the right.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasSelected))]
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
	/// Says whether a page is chosen.
	/// </summary>
	/// <returns>Whether one is.</returns>
	private bool HasSelected()
	{
		return this.selected is not null;
	}

	/// <summary>
	/// Says whether there is a page before the one chosen.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanMoveEarlier()
	{
		return this.selected is { Number: > 1 };
	}

	/// <summary>
	/// Says whether there is a page after the one chosen.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool CanMoveLater()
	{
		return this.selected is PageItem page && page.Number < this.items.Count;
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
