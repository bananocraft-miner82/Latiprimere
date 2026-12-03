using System.Collections.ObjectModel;

namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// Entries newest first, at most a number of them, and those a filter lets through, for a list to show.
/// </summary>
/// <typeparam name="T">The kind of entry.</typeparam>
internal sealed class FilteredList<T>
	where T : class
{
	private readonly List<T> all = [];        // Every entry, newest first
	private readonly int capacity;            // How many are kept
	private Func<T, bool> filter = _ => true; // Which are shown

	/// <summary>
	/// Initialises a new instance of the <see cref="FilteredList{T}"/> class.
	/// </summary>
	/// <param name="capacity">How many entries it keeps, as its source does.</param>
	public FilteredList(int capacity)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

		this.capacity = capacity;
	}

	/// <summary>Gets every entry kept, newest first.</summary>
	public IReadOnlyList<T> All
	{
		get
		{
			return this.all;
		}
	}

	/// <summary>Gets the entries the filter lets through, newest first.</summary>
	public ObservableCollection<T> Shown { get; } = [];

	/// <summary>
	/// Adds entries, dropping the oldest beyond the capacity.
	/// </summary>
	/// <param name="oldestFirst">The entries, oldest first, as they arrived.</param>
	public void Add(IReadOnlyList<T> oldestFirst)
	{
		ArgumentNullException.ThrowIfNull(oldestFirst);

		foreach (T entry in oldestFirst)
		{
			this.all.Insert(0, entry);

			if (this.filter(entry))
			{
				this.Shown.Insert(0, entry);
			}
		}

		// The oldest go, and if shown, they are the last shown
		while (this.all.Count > this.capacity)
		{
			T dropped = this.all[^1];

			this.all.RemoveAt(this.all.Count - 1);

			if (this.Shown.Count > 0 && ReferenceEquals(this.Shown[^1], dropped))
			{
				this.Shown.RemoveAt(this.Shown.Count - 1);
			}
		}
	}

	/// <summary>
	/// Shows only the entries a filter lets through, from now on.
	/// </summary>
	/// <param name="shown">The filter.</param>
	public void Filter(Func<T, bool> shown)
	{
		ArgumentNullException.ThrowIfNull(shown);

		this.filter = shown;
		this.Shown.Clear();

		foreach (T entry in this.all.Where(shown))
		{
			this.Shown.Add(entry);
		}
	}

	/// <summary>
	/// Forgets every entry.
	/// </summary>
	public void Clear()
	{
		this.all.Clear();
		this.Shown.Clear();
	}
}
