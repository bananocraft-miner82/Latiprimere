using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// An item in the outline, as the tree shows it. Updated in place after each edit, so the tree keeps what's expanded
/// and what's chosen.
/// </summary>
internal sealed partial class OutlineNodeViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="OutlineNodeViewModel"/> class.
	/// </summary>
	/// <param name="item">The item it shows.</param>
	public OutlineNodeViewModel(OutlineItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		this.Target = item.Target;
		this.Title = item.Title;
		this.Summary = item.Summary;

		foreach (OutlineItem child in item.Children)
		{
			this.Children.Add(new OutlineNodeViewModel(child));
		}

		// The document and its parts start open; the elements in them start closed, unless there are few, and a cell,
		// which says what's in it itself
		this.IsExpanded = item.Target.Kind == OutlineTargetKind.Document || (item.Target.Kind != OutlineTargetKind.TableCell && (item.Target.Path is { IsRoot: true } || item.Children.Count <= 3));
	}

	/// <summary>Gets the items below it.</summary>
	public ObservableCollection<OutlineNodeViewModel> Children { get; } = new ObservableCollection<OutlineNodeViewModel>();

	/// <summary>Gets or sets what it stands for.</summary>
	[ObservableProperty]
	public partial OutlineTarget Target { get; set; }

	/// <summary>Gets or sets its title.</summary>
	[ObservableProperty]
	public partial string Title { get; set; }

	/// <summary>Gets or sets a short summary of what it holds.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasSummary))]
	public partial string Summary { get; set; }

	/// <summary>Gets or sets a value indicating whether the items below it are shown.</summary>
	[ObservableProperty]
	public partial bool IsExpanded { get; set; }

	/// <summary>Gets or sets a value indicating whether an element dragged in the outline would go before this one.</summary>
	[ObservableProperty]
	public partial bool IsDropBefore { get; set; }

	/// <summary>Gets or sets a value indicating whether an element dragged in the outline would go into this one.</summary>
	[ObservableProperty]
	public partial bool IsDropInto { get; set; }

	/// <summary>Gets or sets a value indicating whether an element dragged in the outline would go after this one.</summary>
	[ObservableProperty]
	public partial bool IsDropAfter { get; set; }

	/// <summary>Gets a value indicating whether it has a summary to show.</summary>
	public bool HasSummary
	{
		get
		{
			return this.Summary.Length > 0;
		}
	}

	/// <summary>
	/// Shows an item in its place, keeping the nodes below that are still there.
	/// </summary>
	/// <param name="item">The item.</param>
	public void Update(OutlineItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		this.Target = item.Target;
		this.Title = item.Title;
		this.Summary = item.Summary;

		for (int i = 0; i < item.Children.Count; i++)
		{
			if (i < this.Children.Count)
			{
				this.Children[i].Update(item.Children[i]);
			}
			else
			{
				this.Children.Add(new OutlineNodeViewModel(item.Children[i]));
			}
		}

		while (this.Children.Count > item.Children.Count)
		{
			this.Children.RemoveAt(this.Children.Count - 1);
		}
	}

	/// <summary>
	/// Opens every item above an item, so it shows.
	/// </summary>
	/// <param name="target">What the item shows.</param>
	/// <returns>Whether the item is this one or below it.</returns>
	public bool Reveal(OutlineTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		if (this.Target == target)
		{
			return true;
		}

		foreach (OutlineNodeViewModel child in this.Children)
		{
			if (child.Reveal(target))
			{
				this.IsExpanded = true;

				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Clears the marks of where a dragged element would go, here and below.
	/// </summary>
	public void ClearDrop()
	{
		this.IsDropBefore = false;
		this.IsDropInto = false;
		this.IsDropAfter = false;

		foreach (OutlineNodeViewModel child in this.Children)
		{
			child.ClearDrop();
		}
	}

	/// <summary>
	/// Finds the node that stands for a target, here or below.
	/// </summary>
	/// <param name="target">The target.</param>
	/// <returns>The node, or <see langword="null"/> if none stands for it.</returns>
	public OutlineNodeViewModel? Find(OutlineTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		if (this.Target == target)
		{
			return this;
		}

		foreach (OutlineNodeViewModel child in this.Children)
		{
			if (child.Find(target) is OutlineNodeViewModel found)
			{
				return found;
			}
		}

		return null;
	}
}
