using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A tile of the toolbox (ADR 0081, D7 as amended on 2026-12-18): a kind of element or a ready-made block, with its icon, its name and
/// what it is, in its group.
/// </summary>
internal sealed partial class ToolboxTileViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ToolboxTileViewModel"/> class.
	/// </summary>
	/// <param name="source">What it inserts: a kind of element, or a saved block.</param>
	/// <param name="name">Its name.</param>
	/// <param name="description">What it is, in a few words.</param>
	/// <param name="group">The name of its group.</param>
	/// <param name="iconData">Its icon, as path data on a 24 by 24 grid.</param>
	/// <param name="keys">What the keys and the pointer do with it, for screen readers and its tooltip.</param>
	public ToolboxTileViewModel(NewElementSource source, string name, string description, string group, string iconData, string keys)
	{
		this.Source = source;
		this.Name = name;
		this.Description = description;
		this.Group = group;
		this.IconData = iconData;
		this.HelpText = description + ". " + keys;
		this.ToolTip = name + "\n" + description + "\n" + keys;
	}

	/// <summary>Gets what it inserts: a kind of element, or a saved block.</summary>
	public NewElementSource Source { get; }

	/// <summary>Gets the kind of element it inserts, or <see langword="null"/> for a saved block.</summary>
	public NewElementKind? Kind
	{
		get
		{
			return this.Source.Kind;
		}
	}

	/// <summary>Gets the saved block it inserts, or <see langword="null"/> for a kind of element.</summary>
	public SavedBlock? Saved
	{
		get
		{
			return this.Source.Saved;
		}
	}

	/// <summary>Gets its name.</summary>
	public string Name { get; }

	/// <summary>Gets what it is.</summary>
	public string Description { get; }

	/// <summary>Gets the name of its group.</summary>
	public string Group { get; }

	/// <summary>Gets its icon, as path data on a 24 by 24 grid.</summary>
	public string IconData { get; }

	/// <summary>Gets what a screen reader says after its name: what it is, and what the keys do.</summary>
	public string HelpText { get; }

	/// <summary>Gets its tooltip: its name, what it is, and what the keys do.</summary>
	public string ToolTip { get; }

	/// <summary>Gets or sets a value indicating whether it's the first of its group shown.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ShowsGroupName), nameof(ShowsGroupRule))]
	public partial bool IsFirstInGroup { get; set; }

	/// <summary>Gets or sets a value indicating whether it's the first tile shown.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ShowsGroupRule))]
	public partial bool IsFirst { get; set; }

	/// <summary>Gets or sets a value indicating whether the toolbox shows icons only.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ShowsName), nameof(ShowsGroupName), nameof(ShowsGroupRule))]
	public partial bool IsCompact { get; set; }

	/// <summary>Gets or sets a value indicating whether the tile is picked up, to be put down on the pages.</summary>
	[ObservableProperty]
	public partial bool IsHeld { get; set; }

	/// <summary>Gets a value indicating whether its name is shown beside its icon.</summary>
	public bool ShowsName
	{
		get
		{
			return !this.IsCompact;
		}
	}

	/// <summary>Gets a value indicating whether its group's name is shown above it.</summary>
	public bool ShowsGroupName
	{
		get
		{
			return this.IsFirstInGroup && !this.IsCompact;
		}
	}

	/// <summary>Gets a value indicating whether a rule is drawn above it, where icons only show where a group starts.</summary>
	public bool ShowsGroupRule
	{
		get
		{
			return this.IsFirstInGroup && this.IsCompact && !this.IsFirst;
		}
	}
}
