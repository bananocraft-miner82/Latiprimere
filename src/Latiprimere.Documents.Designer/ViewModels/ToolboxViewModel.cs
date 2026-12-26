using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The toolbox (ADR 0081, D7 as amended on 2026-12-18): a tile for each kind of element, with an icon and a name, in
/// four groups, the ready-made blocks in a fifth and the user's own in a sixth, filtered as the user types, or shown as
/// icons only; a tile inserts its element after the chosen element, or into it when it holds a list.
/// </summary>
internal sealed partial class ToolboxViewModel : ObservableObject
{
	/// <summary>Inserts a new element, and says whether it was inserted.</summary>
	private readonly Func<NewElementSource, bool> insert;

	/// <summary>The tiles that are always there.</summary>
	private readonly IReadOnlyList<ToolboxTileViewModel> ownTiles;

	/// <summary>The user's blocks' tiles, by name, or <see langword="null"/> while saving blocks isn't offered.</summary>
	private IReadOnlyList<ToolboxTileViewModel>? savedTiles;

	/// <summary>
	/// Initialises a new instance of the <see cref="ToolboxViewModel"/> class.
	/// </summary>
	/// <param name="insert">Inserts a new element, and says whether it was inserted.</param>
	public ToolboxViewModel(Func<NewElementSource, bool> insert)
	{
		ArgumentNullException.ThrowIfNull(insert);

		this.insert = insert;
		string keys = DesignerStrings.ToolboxKeys;
		string content = DesignerStrings.ToolboxGroupContent;
		string shapes = DesignerStrings.ToolboxGroupShapes;
		string layout = DesignerStrings.ToolboxGroupLayout;
		string flow = DesignerStrings.ToolboxGroupFlow;
		string blocks = DesignerStrings.ToolboxGroupBlocks;

		this.ownTiles =
		[
			new ToolboxTileViewModel(NewElementKind.Text, DesignerStrings.ElementText, DesignerStrings.ToolboxAboutText, content, ToolboxIcons.Text, keys),
			new ToolboxTileViewModel(NewElementKind.Image, DesignerStrings.ElementImage, DesignerStrings.ToolboxAboutImage, content, ToolboxIcons.Image, keys),
			new ToolboxTileViewModel(NewElementKind.Barcode, DesignerStrings.ElementBarcode, DesignerStrings.ToolboxAboutBarcode, content, ToolboxIcons.Barcode, keys),
			new ToolboxTileViewModel(NewElementKind.Table, DesignerStrings.ElementTable, DesignerStrings.ToolboxAboutTable, content, ToolboxIcons.Table, keys),
			new ToolboxTileViewModel(NewElementKind.PageNumber, DesignerStrings.ElementPageNumber, DesignerStrings.ToolboxAboutPageNumber, content, ToolboxIcons.PageNumber, keys),
			new ToolboxTileViewModel(NewElementKind.Line, DesignerStrings.ElementLine, DesignerStrings.ToolboxAboutLine, shapes, ToolboxIcons.Line, keys),
			new ToolboxTileViewModel(NewElementKind.Box, DesignerStrings.ElementBox, DesignerStrings.ToolboxAboutBox, shapes, ToolboxIcons.Box, keys),
			new ToolboxTileViewModel(NewElementKind.Ellipse, DesignerStrings.ElementEllipse, DesignerStrings.ToolboxAboutEllipse, shapes, ToolboxIcons.Ellipse, keys),
			new ToolboxTileViewModel(NewElementKind.Panel, DesignerStrings.ElementPanel, DesignerStrings.ToolboxAboutPanel, layout, ToolboxIcons.Panel, keys),
			new ToolboxTileViewModel(NewElementKind.Spacer, DesignerStrings.ElementSpacer, DesignerStrings.ToolboxAboutSpacer, flow, ToolboxIcons.Spacer, keys),
			new ToolboxTileViewModel(NewElementKind.PageBreak, DesignerStrings.ElementPageBreak, DesignerStrings.ToolboxAboutPageBreak, flow, ToolboxIcons.PageBreak, keys),
			new ToolboxTileViewModel(NewElementKind.Heading, DesignerStrings.BlockHeading, DesignerStrings.ToolboxAboutHeading, blocks, ToolboxIcons.Heading, keys),
			new ToolboxTileViewModel(NewElementKind.LabelValue, DesignerStrings.BlockLabelValue, DesignerStrings.ToolboxAboutLabelValue, blocks, ToolboxIcons.LabelValue, keys),
			new ToolboxTileViewModel(NewElementKind.Address, DesignerStrings.BlockAddress, DesignerStrings.ToolboxAboutAddress, blocks, ToolboxIcons.Address, keys),
			new ToolboxTileViewModel(NewElementKind.Total, DesignerStrings.BlockTotal, DesignerStrings.ToolboxAboutTotal, blocks, ToolboxIcons.Total, keys),
			new ToolboxTileViewModel(NewElementKind.Letterhead, DesignerStrings.BlockLetterhead, DesignerStrings.ToolboxAboutLetterhead, blocks, ToolboxIcons.Letterhead, keys),
			new ToolboxTileViewModel(NewElementKind.TwoColumns, DesignerStrings.BlockTwoColumns, DesignerStrings.ToolboxAboutTwoColumns, blocks, ToolboxIcons.TwoColumns, keys),
			new ToolboxTileViewModel(NewElementKind.Signature, DesignerStrings.BlockSignature, DesignerStrings.ToolboxAboutSignature, blocks, ToolboxIcons.Signature, keys)
		];

		this.Refresh();
	}

	/// <summary>Gets every tile, in their groups' order, the user's blocks last.</summary>
	public IEnumerable<ToolboxTileViewModel> AllTiles
	{
		get
		{
			return this.ownTiles.Concat(this.savedTiles ?? []);
		}
	}

	/// <summary>Gets the tiles shown: those the filter matches.</summary>
	public ObservableCollection<ToolboxTileViewModel> Tiles { get; } = new ObservableCollection<ToolboxTileViewModel>();

	/// <summary>Gets or sets the text the tiles are filtered by: in a tile's name, what it is, or its group's name.</summary>
	[ObservableProperty]
	public partial string Filter { get; set; } = string.Empty;

	/// <summary>Gets or sets a value indicating whether the tiles show icons only, with no names and no filter.</summary>
	[ObservableProperty]
	public partial bool IsCompact { get; set; }

	/// <summary>Gets or sets the tile chosen, which Enter inserts.</summary>
	[ObservableProperty]
	public partial ToolboxTileViewModel? SelectedTile { get; set; }

	/// <summary>
	/// Gets or sets the tile picked up by a click, whose element the next click on the pages puts there (ADR 0081, D7
	/// as amended on 2026-12-18), or <see langword="null"/>.
	/// </summary>
	[ObservableProperty]
	public partial ToolboxTileViewModel? Held { get; set; }

	/// <summary>Gets a value indicating whether to say how to save a block, where the user's will be, as there are none
	/// yet.</summary>
	public bool ShowsSavedHint
	{
		get
		{
			return this.savedTiles is { Count: 0 } && !this.IsCompact && this.Filter.Trim().Length == 0;
		}
	}

	/// <summary>Gets a value indicating whether the filter matches no tile.</summary>
	public bool HasNoMatch
	{
		get
		{
			return this.Tiles.Count == 0;
		}
	}

	/// <summary>
	/// Shows the user's blocks, by name, in a group of their own. A tile whose block stays is kept, so it stays chosen.
	/// </summary>
	/// <param name="blocks">The blocks, or <see langword="null"/> when saving them isn't offered.</param>
	public void ShowSaved(IReadOnlyList<SavedBlock>? blocks)
	{
		IReadOnlyList<ToolboxTileViewModel> before = this.savedTiles ?? [];

		this.savedTiles = blocks?
			.OrderBy(block => block.Name, StringComparer.CurrentCultureIgnoreCase)
			.Select(block => before.FirstOrDefault(tile => ReferenceEquals(tile.Saved, block)) ?? this.TileOf(block))
			.ToList();

		if (this.Held is ToolboxTileViewModel held && !this.AllTiles.Contains(held))
		{
			this.Held = null;
		}

		this.Refresh();
	}

	/// <summary>
	/// Finds the next tile shown whose name starts with a letter, after the chosen one and round to the start, as
	/// typing a letter in a list does.
	/// </summary>
	/// <param name="letter">The letter.</param>
	/// <returns>The tile, or <see langword="null"/> where none starts with it.</returns>
	public ToolboxTileViewModel? NextStartingWith(char letter)
	{
		int start = this.SelectedTile is ToolboxTileViewModel chosen ? this.Tiles.IndexOf(chosen) : -1;

		for (int step = 1; step <= this.Tiles.Count; step++)
		{
			ToolboxTileViewModel tile = this.Tiles[(start + step + this.Tiles.Count) % this.Tiles.Count];

			if (tile.Name.StartsWith(letter.ToString(), true, CultureInfo.CurrentCulture))
			{
				return tile;
			}
		}

		return null;
	}

	/// <summary>
	/// Inserts a tile's element: after the chosen element, or into it when it holds a list.
	/// </summary>
	/// <param name="tile">The tile, or <see langword="null"/> for the chosen one.</param>
	/// <returns>Whether it was inserted.</returns>
	public bool InsertTile(ToolboxTileViewModel? tile)
	{
		ToolboxTileViewModel? inserted = tile ?? this.SelectedTile;

		return inserted is not null && this.insert(inserted.Source);
	}

	/// <summary>
	/// Inserts a tile's element.
	/// </summary>
	/// <param name="tile">The tile, or <see langword="null"/> for the chosen one.</param>
	[RelayCommand]
	private void Insert(ToolboxTileViewModel? tile)
	{
		this.InsertTile(tile);
	}

	/// <summary>
	/// Marks the tile picked up, and no other.
	/// </summary>
	/// <param name="oldValue">The tile held before.</param>
	/// <param name="newValue">The tile held now.</param>
	partial void OnHeldChanged(ToolboxTileViewModel? oldValue, ToolboxTileViewModel? newValue)
	{
		if (oldValue is not null)
		{
			oldValue.IsHeld = false;
		}

		if (newValue is not null)
		{
			newValue.IsHeld = true;
		}
	}

	/// <summary>
	/// Shows the tiles the new filter matches.
	/// </summary>
	/// <param name="value">The filter.</param>
	partial void OnFilterChanged(string value)
	{
		this.Refresh();
	}

	/// <summary>
	/// Shows the tiles as icons only, or with their names; with icons only there's no room for the filter, so it's
	/// cleared.
	/// </summary>
	/// <param name="value">Whether it's icons only.</param>
	partial void OnIsCompactChanged(bool value)
	{
		foreach (ToolboxTileViewModel tile in this.AllTiles)
		{
			tile.IsCompact = value;
		}

		if (value)
		{
			this.Filter = string.Empty;
		}

		this.OnPropertyChanged(nameof(this.ShowsSavedHint));
	}

	/// <summary>
	/// Shows the tiles the filter matches, marking the first of each group, and keeps the chosen tile if it's still
	/// shown.
	/// </summary>
	private void Refresh()
	{
		string filter = this.Filter.Trim();
		ToolboxTileViewModel? chosen = this.SelectedTile;
		this.Tiles.Clear();
		string? group = null;

		foreach (ToolboxTileViewModel tile in this.AllTiles.Where(tile => ToolboxViewModel.Matches(tile, filter)))
		{
			tile.IsFirst = this.Tiles.Count == 0;
			tile.IsFirstInGroup = tile.Group != group;
			group = tile.Group;
			this.Tiles.Add(tile);
		}

		this.SelectedTile = chosen is not null && this.Tiles.Contains(chosen) ? chosen : null;
		this.OnPropertyChanged(nameof(this.HasNoMatch));
		this.OnPropertyChanged(nameof(this.ShowsSavedHint));
	}

	/// <summary>
	/// Makes a saved block's tile.
	/// </summary>
	/// <param name="block">The block.</param>
	/// <returns>The tile.</returns>
	private ToolboxTileViewModel TileOf(SavedBlock block)
	{
		return new ToolboxTileViewModel
		(
			new NewElementSource(block),
			block.Name,
			block.IsReadOnly ? DesignerStrings.ToolboxAboutReadOnly : DesignerStrings.ToolboxAboutSaved,
			DesignerStrings.ToolboxGroupSaved,
			ToolboxIcons.Saved,
			block.IsReadOnly ? DesignerStrings.ToolboxKeys : DesignerStrings.ToolboxKeys + ". " + DesignerStrings.ToolboxKeysSaved
		)
		{
			IsCompact = this.IsCompact
		};
	}

	/// <summary>
	/// Gets a value indicating whether a tile matches a filter.
	/// </summary>
	/// <param name="tile">The tile.</param>
	/// <param name="filter">The filter, trimmed; empty matches every tile.</param>
	/// <returns>Whether it matches.</returns>
	private static bool Matches(ToolboxTileViewModel tile, string filter)
	{
		CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;
		CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

		return filter.Length == 0
			|| compare.IndexOf(tile.Name, filter, options) >= 0
			|| compare.IndexOf(tile.Description, filter, options) >= 0
			|| compare.IndexOf(tile.Group, filter, options) >= 0;
	}
}
