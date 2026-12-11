using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// A tab of the Diagnostics page listing what was collected, newest first: a text filter, Clear, Copy for the entry
/// chosen and "Copy all shown", and how many older entries were dropped (ADR 0068, "DA-6 in detail").
/// </summary>
/// <typeparam name="T">The kind of entry.</typeparam>
/// <remarks>
/// The entries are collected on whatever thread made them; <see cref="Refresh"/>, which the page calls on the UI
/// thread while it is open, puts those that are new in the list a batch at a time.
/// </remarks>
internal abstract class CollectedListViewModel<T> : ObservableObject
	where T : class
{
	private readonly CappedLog<T> source;    // What was collected
	private readonly IClipboardWriter clipboard; // Where Copy puts the text
	private readonly FilteredList<T> list;   // What is kept and shown
	private long lastSequence;               // The last entry read from the source
	private string filterText = string.Empty; // The text filter
	private T? selectedEntry;                // The entry chosen, or null
	private string? droppedText;             // How many were dropped, or null for none

	/// <summary>
	/// Initialises a new instance of the <see cref="CollectedListViewModel{T}"/> class.
	/// </summary>
	/// <param name="source">What was collected.</param>
	/// <param name="clipboard">Where Copy puts the text.</param>
	protected CollectedListViewModel(CappedLog<T> source, IClipboardWriter clipboard)
	{
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(clipboard);

		this.source = source;
		this.clipboard = clipboard;
		this.list = new FilteredList<T>(source.Capacity);
		this.ClearCommand = new RelayCommand(this.Clear);
		this.CopySelectedCommand = new AsyncRelayCommand(this.CopySelectedAsync, () => this.SelectedEntry != null);
		this.CopyAllCommand = new AsyncRelayCommand(this.CopyAllAsync, () => this.Entries.Count > 0);
		this.list.Shown.CollectionChanged += (_, _) => this.OnShownChanged();
	}

	/// <summary>Gets the entries shown, newest first.</summary>
	public ObservableCollection<T> Entries
	{
		get
		{
			return this.list.Shown;
		}
	}

	/// <summary>Gets every entry kept, newest first, whether shown or not.</summary>
	public IReadOnlyList<T> Collected
	{
		get
		{
			return this.list.All;
		}
	}

	/// <summary>Gets or sets the text filter: an entry is shown if it has the text anywhere, ignoring case.</summary>
	public string FilterText
	{
		get
		{
			return this.filterText;
		}

		set
		{
			if (this.SetProperty(ref this.filterText, value ?? string.Empty))
			{
				this.Refilter();
			}
		}
	}

	/// <summary>Gets or sets the entry chosen, or null.</summary>
	public T? SelectedEntry
	{
		get
		{
			return this.selectedEntry;
		}

		set
		{
			if (this.SetProperty(ref this.selectedEntry, value))
			{
				this.CopySelectedCommand.NotifyCanExecuteChanged();
			}
		}
	}

	/// <summary>Gets how many older entries were dropped, in words, or null when none were.</summary>
	public string? DroppedText
	{
		get
		{
			return this.droppedText;
		}

		private set
		{
			this.SetProperty(ref this.droppedText, value);
		}
	}

	/// <summary>Gets what the list says when it shows nothing, or null when it shows something.</summary>
	public string? EmptyText
	{
		get
		{
			if (this.Entries.Count > 0)
			{
				return null;
			}

			return this.Collected.Count == 0 ? this.NothingCollectedText : DemoStrings.DiagnosticsNothingMatches;
		}
	}

	/// <summary>Gets the command that forgets everything collected so far.</summary>
	public IRelayCommand ClearCommand { get; }

	/// <summary>Gets the command that copies the entry chosen.</summary>
	public IAsyncRelayCommand CopySelectedCommand { get; }

	/// <summary>Gets the command that copies every entry shown.</summary>
	public IAsyncRelayCommand CopyAllCommand { get; }

	/// <summary>Gets what the list says before anything is collected.</summary>
	protected abstract string NothingCollectedText { get; }

	/// <summary>
	/// Puts what was collected since the last refresh in the list.
	/// </summary>
	public void Refresh()
	{
		CappedLogRead<T> read = this.source.ReadAfter(this.lastSequence);

		this.lastSequence = read.LastSequence;

		if (read.Entries.Count > 0)
		{
			this.OnCollected(read.Entries);
			this.list.Add(read.Entries);
		}

		this.DroppedText = read.Dropped > 0 ? DemoStrings.FormatDiagnosticsDropped(read.Dropped) : null;
	}

	/// <summary>
	/// Checks whether an entry has a text, for the text filter.
	/// </summary>
	/// <param name="entry">The entry.</param>
	/// <param name="text">The text, trimmed and not empty.</param>
	/// <returns>Whether it has it.</returns>
	protected abstract bool HasText(T entry, string text);

	/// <summary>
	/// Gives an entry as text, to copy.
	/// </summary>
	/// <param name="entry">The entry.</param>
	/// <returns>The text.</returns>
	protected abstract string ToText(T entry);

	/// <summary>
	/// Checks whether an entry is shown: by default, whether it passes the text filter.
	/// </summary>
	/// <param name="entry">The entry.</param>
	/// <returns>Whether it is shown.</returns>
	protected virtual bool IsShown(T entry)
	{
		string text = this.FilterText.Trim();

		return text.Length == 0 || this.HasText(entry, text);
	}

	/// <summary>
	/// Called with entries newly collected, before they are listed.
	/// </summary>
	/// <param name="entries">The entries, oldest first.</param>
	protected virtual void OnCollected(IReadOnlyList<T> entries)
	{
	}

	/// <summary>
	/// Shows the entries the filters let through now, keeping the entry chosen if it still is.
	/// </summary>
	protected void Refilter()
	{
		T? selected = this.SelectedEntry;

		this.list.Filter(this.IsShown);
		this.SelectedEntry = selected != null && this.Entries.Contains(selected) ? selected : null;
	}

	/// <summary>
	/// Forgets everything collected so far, here and where it was collected.
	/// </summary>
	private void Clear()
	{
		this.source.Clear();
		this.list.Clear();
		this.SelectedEntry = null;
		this.DroppedText = null;
	}

	/// <summary>
	/// Copies the entry chosen.
	/// </summary>
	/// <returns>A task that completes once it is copied.</returns>
	private async Task CopySelectedAsync()
	{
		if (this.SelectedEntry is T entry)
		{
			await this.clipboard.SetTextAsync(this.ToText(entry));
		}
	}

	/// <summary>
	/// Copies every entry shown, newest first, one after another.
	/// </summary>
	/// <returns>A task that completes once they are copied.</returns>
	private async Task CopyAllAsync()
	{
		await this.clipboard.SetTextAsync(string.Join(Environment.NewLine, this.Entries.Select(this.ToText)));
	}

	/// <summary>
	/// Updates what depends on the entries shown.
	/// </summary>
	private void OnShownChanged()
	{
		this.OnPropertyChanged(nameof(this.EmptyText));
		this.CopyAllCommand.NotifyCanExecuteChanged();
	}
}
