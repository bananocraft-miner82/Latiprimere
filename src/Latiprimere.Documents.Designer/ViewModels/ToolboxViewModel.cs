using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The toolbox (ADR 0081, D7 as amended on 2026-12-18): a tile for each kind of element, with an icon and a name, in
/// four groups, filtered as the user types, or shown as icons only; a tile inserts its element as the toolbar's Insert
/// menu did, after the chosen element, or into it when it holds a list.
/// </summary>
internal sealed partial class ToolboxViewModel : ObservableObject
{
	/// <summary>Inserts an element of a kind, and says whether it was inserted.</summary>
	private readonly Func<NewElementKind, bool> insert;

	/// <summary>
	/// Initialises a new instance of the <see cref="ToolboxViewModel"/> class.
	/// </summary>
	/// <param name="insert">Inserts an element of a kind, and says whether it was inserted.</param>
	public ToolboxViewModel(Func<NewElementKind, bool> insert)
	{
		ArgumentNullException.ThrowIfNull(insert);

		this.insert = insert;
		string keys = DesignerStrings.ToolboxKeys;
		string content = DesignerStrings.ToolboxGroupContent;
		string shapes = DesignerStrings.ToolboxGroupShapes;
		string layout = DesignerStrings.ToolboxGroupLayout;
		string flow = DesignerStrings.ToolboxGroupFlow;

		this.AllTiles =
		[
			new ToolboxTileViewModel(NewElementKind.Text, DesignerStrings.ElementText, DesignerStrings.ToolboxAboutText, content, ToolboxIcons.Text, keys),
			new ToolboxTileViewModel(NewElementKind.Image, DesignerStrings.ElementImage, DesignerStrings.ToolboxAboutImage, content, ToolboxIcons.Image, keys),
			new ToolboxTileViewModel(NewElementKind.Barcode, DesignerStrings.ElementBarcode, DesignerStrings.ToolboxAboutBarcode, content, ToolboxIcons.Barcode, keys),
			new ToolboxTileViewModel(NewElementKind.Table, DesignerStrings.ElementTable, DesignerStrings.ToolboxAboutTable, content, ToolboxIcons.Table, keys),
			new ToolboxTileViewModel(NewElementKind.Line, DesignerStrings.ElementLine, DesignerStrings.ToolboxAboutLine, shapes, ToolboxIcons.Line, keys),
			new ToolboxTileViewModel(NewElementKind.Box, DesignerStrings.ElementBox, DesignerStrings.ToolboxAboutBox, shapes, ToolboxIcons.Box, keys),
			new ToolboxTileViewModel(NewElementKind.Ellipse, DesignerStrings.ElementEllipse, DesignerStrings.ToolboxAboutEllipse, shapes, ToolboxIcons.Ellipse, keys),
			new ToolboxTileViewModel(NewElementKind.Column, DesignerStrings.ElementColumn, DesignerStrings.ToolboxAboutColumn, layout, ToolboxIcons.Column, keys),
			new ToolboxTileViewModel(NewElementKind.Row, DesignerStrings.ElementRow, DesignerStrings.ToolboxAboutRow, layout, ToolboxIcons.Row, keys),
			new ToolboxTileViewModel(NewElementKind.Layers, DesignerStrings.ElementLayers, DesignerStrings.ToolboxAboutLayers, layout, ToolboxIcons.Layers, keys),
			new ToolboxTileViewModel(NewElementKind.Absolute, DesignerStrings.ElementAbsolute, DesignerStrings.ToolboxAboutAbsolute, layout, ToolboxIcons.Absolute, keys),
			new ToolboxTileViewModel(NewElementKind.Spacer, DesignerStrings.ElementSpacer, DesignerStrings.ToolboxAboutSpacer, flow, ToolboxIcons.Spacer, keys),
			new ToolboxTileViewModel(NewElementKind.PageBreak, DesignerStrings.ElementPageBreak, DesignerStrings.ToolboxAboutPageBreak, flow, ToolboxIcons.PageBreak, keys),
		];

		this.Refresh();
	}

	/// <summary>Gets every tile, in their groups' order.</summary>
	public IReadOnlyList<ToolboxTileViewModel> AllTiles { get; }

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

	/// <summary>Gets a value indicating whether the filter matches no tile.</summary>
	public bool HasNoMatch
	{
		get
		{
			return this.Tiles.Count == 0;
		}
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

		return inserted is not null && this.insert(inserted.Kind);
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
