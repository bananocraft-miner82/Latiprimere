using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.ViewModels;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The toolbox's view model (ADR 0081, D7 as amended on 2026-12-18): a tile for every kind of element, in four
/// groups with the blocks in a fifth, filtered as the user types or shown as icons only, found by a letter, and inserting its element.
/// </summary>
public sealed class ToolboxViewModelTests
{
	[Fact]
	public void GivenTheToolboxWhenMadeThenEveryKindHasATileInItsGroupWithAnIconAndHelp()
	{
		// Act
		ToolboxViewModel toolbox = new ToolboxViewModel(_ => true);

		// Assert
		Assert.Equal(Enum.GetValues<NewElementKind>().Order(), toolbox.Tiles.Select(tile => tile.Kind!.Value).Order());
		Assert.Equal(["Content", "Shapes", "Layout", "Flow", "Blocks"], toolbox.Tiles.Select(tile => tile.Group).Distinct());
		Assert.Equal(["Text", "Line", "Panel", "Spacer", "Heading"], toolbox.Tiles.Where(tile => tile.IsFirstInGroup).Select(tile => tile.Kind.ToString()));
		Assert.True(toolbox.Tiles[0].IsFirst);
		Assert.All(toolbox.Tiles, tile =>
		{
			Assert.False(string.IsNullOrWhiteSpace(tile.IconData));
			Assert.StartsWith(tile.Description + ". ", tile.HelpText, StringComparison.Ordinal);
			Assert.Contains("Enter", tile.HelpText, StringComparison.Ordinal);
			Assert.True(tile.ShowsName);
		});
		Assert.False(toolbox.HasNoMatch);
	}

	[Theory]
	[InlineData("bar", new[] { "Barcode" })]
	[InlineData("SHAPES", new[] { "Line", "Box", "Ellipse" })]
	[InlineData("side by side", new[] { "Panel" })]
	[InlineData("  page ", new[] { "PageNumber", "PageBreak", "Signature" })]
	[InlineData("logo", new[] { "Letterhead" })]
	[InlineData("zzz", new string[0])]
	public void GivenAFilterWhenTypedThenOnlyTheTilesItMatchesAreShown(string filter, string[] expected)
	{
		// Arrange
		ToolboxViewModel toolbox = new ToolboxViewModel(_ => true);

		// Act
		toolbox.Filter = filter;

		// Assert
		Assert.Equal(expected, toolbox.Tiles.Select(tile => tile.Kind.ToString()));
		Assert.Equal(expected.Length == 0, toolbox.HasNoMatch);
		Assert.All(toolbox.Tiles.Take(1), tile => Assert.True(tile.IsFirstInGroup));
	}

	[Fact]
	public void GivenAChosenTileWhenTheFilterHidesItThenNoneIsChosen()
	{
		// Arrange
		ToolboxViewModel toolbox = new ToolboxViewModel(_ => true);
		toolbox.SelectedTile = toolbox.Tiles[2];

		// Act
		toolbox.Filter = "bar";
		ToolboxTileViewModel? kept = toolbox.SelectedTile;
		toolbox.Filter = "line";

		// Assert
		Assert.Same(toolbox.AllTiles.ElementAt(2), kept);
		Assert.Null(toolbox.SelectedTile);
	}

	[Fact]
	public void GivenAFilterWhenIconsOnlyAreShownThenTheFilterIsClearedAndGroupsAreRuled()
	{
		// Arrange
		ToolboxViewModel toolbox = new ToolboxViewModel(_ => true);
		toolbox.Filter = "bar";

		// Act
		toolbox.IsCompact = true;

		// Assert
		Assert.Equal(string.Empty, toolbox.Filter);
		Assert.Equal(18, toolbox.Tiles.Count);
		Assert.All(toolbox.Tiles, tile => Assert.False(tile.ShowsName || tile.ShowsGroupName));
		Assert.Equal(4, toolbox.Tiles.Count(tile => tile.ShowsGroupRule));
	}

	[Fact]
	public void GivenALetterWhenTypedThenTheNextTileItStartsIsFoundRoundToTheStart()
	{
		// Arrange
		ToolboxViewModel toolbox = new ToolboxViewModel(_ => true);

		// Act
		ToolboxTileViewModel? first = toolbox.NextStartingWith('b');
		toolbox.SelectedTile = first;
		ToolboxTileViewModel? second = toolbox.NextStartingWith('B');
		toolbox.SelectedTile = second;
		ToolboxTileViewModel? round = toolbox.NextStartingWith('b');
		ToolboxTileViewModel? none = toolbox.NextStartingWith('q');

		// Assert
		Assert.Equal(NewElementKind.Barcode, first!.Kind);
		Assert.Equal(NewElementKind.Box, second!.Kind);
		Assert.Equal(NewElementKind.Barcode, round!.Kind);
		Assert.Null(none);
	}

	[Fact]
	public void GivenATileWhenInsertedThenItsKindIsInsertedAndWhetherItWasIsSaid()
	{
		// Arrange
		List<NewElementKind> inserted = new List<NewElementKind>();
		ToolboxViewModel toolbox = new ToolboxViewModel(source =>
		{
			inserted.Add(source.Kind!.Value);

			return source.Kind != NewElementKind.PageBreak;
		});

		// Act
		bool nothingChosen = toolbox.InsertTile(null);
		toolbox.SelectedTile = toolbox.Tiles.First(tile => tile.Kind == NewElementKind.Table);
		bool chosen = toolbox.InsertTile(null);
		bool refused = toolbox.InsertTile(toolbox.Tiles.First(tile => tile.Kind == NewElementKind.PageBreak));
		toolbox.InsertCommand.Execute(toolbox.Tiles[0]);

		// Assert
		Assert.False(nothingChosen);
		Assert.True(chosen);
		Assert.False(refused);
		Assert.Equal([NewElementKind.Table, NewElementKind.PageBreak, NewElementKind.Text], inserted);
	}
}
