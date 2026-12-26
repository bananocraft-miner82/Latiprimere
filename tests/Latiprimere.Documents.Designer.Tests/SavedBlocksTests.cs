using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// The user's own blocks through the control, as an application uses it and as the user does in a window (ADR 0081 as
/// amended on 2026-12-26, step 7).
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class SavedBlocksTests(HeadlessSessionFixture headless)
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public async Task GivenNoListOfBlocksWhenShownThenNothingAboutThemIsOffered()
	{
		await this.InWindow(null, shown =>
		{
			// Assert
			Assert.Null(shown.Designer.SavedBlocks);
			Assert.False(shown.SaveItem.IsVisible);
			Assert.False(shown.Designer.ViewModel.SaveAsBlockCommand.CanExecute(null));
			Assert.False(shown.Designer.ViewModel.Toolbox.ShowsSavedHint);

			return Task.CompletedTask;
		});
	}

	[Fact]
	public async Task GivenAnEmptyListWhenAnElementIsSavedByItsNameThenItIsInTheToolboxAndTheApplicationIsTold()
	{
		await this.InWindow([], async shown =>
		{
			// Act
			bool hinted = shown.Designer.ViewModel.Toolbox.ShowsSavedHint;
			bool offered = shown.SaveItem.IsVisible;
			DesignDocument before = shown.Designer.ViewModel.Document;
			shown.Designer.ViewModel.SaveAsBlockCommand.Execute(null);
			await Shown.SettleAsync();
			TextBox name = shown.InPrompt<TextBox>();
			(string? suggested, string? selected, bool focused) = (name.Text, name.SelectedText, name.IsFocused);
			shown.Window.KeyTextInput("My words");
			await shown.PressAsync(Key.Enter, PhysicalKey.Enter);

			// Assert
			Assert.True(hinted);
			Assert.True(offered);
			Assert.Equal(("First", "First", true), (suggested, selected, focused));
			SavedBlocksChangedEventArgs change = Assert.Single(shown.Changes);
			Assert.Equal("My words", change.Added!.Name);
			Assert.Null(change.Removed);
			Assert.Same(change.Added, Assert.Single(shown.Designer.SavedBlocks!));
			Assert.Same(change.Added, shown.Designer.ViewModel.Toolbox.SelectedTile!.Saved);
			Assert.False(shown.Designer.ViewModel.Toolbox.ShowsSavedHint);
			Assert.Equal(DesignerStrings.FormatBlockSaved("My words"), shown.Designer.ViewModel.Canvas.Status);

			// Nothing about the document changes, and the pages have the focus again
			Assert.Same(before, shown.Designer.ViewModel.Document);
			Assert.False(shown.Designer.IsModified);
			Assert.False(shown.Prompt.IsOpen);
			Assert.True(shown.Pages.IsFocused);
		});
	}

	[Fact]
	public async Task GivenANameThatIsTakenWhenTypedThenReplacingIsSaidAndAReadOnlyOneIsRefused()
	{
		SavedBlock own = SavedBlocksTests.Block("Mine");
		SavedBlock company = new SavedBlock("Letterhead", own.Template) { IsReadOnly = true };

		await this.InWindow([own, company], async shown =>
		{
			// Act
			shown.Designer.ViewModel.SaveAsBlockCommand.Execute(null);
			BlockPromptViewModel prompt = shown.Designer.ViewModel.BlockPrompt!;
			prompt.Name = " letterhead ";
			(bool can, string? message) refused = (prompt.ActCommand.CanExecute(null), prompt.Message);
			prompt.Name = "  ";
			bool blank = prompt.ActCommand.CanExecute(null);
			prompt.Name = "MINE";
			(bool can, string? message, string action) replacing = (prompt.ActCommand.CanExecute(null), prompt.Message, prompt.ActionText);
			prompt.ActCommand.Execute(null);
			await Shown.SettleAsync();

			// Assert
			Assert.Equal((false, DesignerStrings.FormatBlockTakenReadOnly("Letterhead")), refused);
			Assert.False(blank);
			Assert.Equal((true, DesignerStrings.FormatBlockTaken("Mine"), DesignerStrings.BlockReplace), replacing);
			SavedBlocksChangedEventArgs change = Assert.Single(shown.Changes);
			Assert.Same(own, change.Removed);
			Assert.Equal("MINE", change.Added!.Name);
			Assert.Equal([change.Added, company], shown.Designer.SavedBlocks!);
		});
	}

	[Fact]
	public async Task GivenABlocksTileWhenF2IsPressedThenItIsRenamedAndKeepsTheFocus()
	{
		SavedBlock block = SavedBlocksTests.Block("Old");

		await this.InWindow([block, SavedBlocksTests.Block("Other")], async shown =>
		{
			// Act
			await shown.FocusTileAsync("Old");
			await shown.PressAsync(Key.F2, PhysicalKey.F2);
			BlockPromptViewModel prompt = shown.Designer.ViewModel.BlockPrompt!;
			prompt.Name = "other";
			bool taken = prompt.ActCommand.CanExecute(null);
			prompt.Name = string.Empty;
			shown.Window.KeyTextInput("New");
			await shown.PressAsync(Key.Enter, PhysicalKey.Enter);

			// Assert
			Assert.False(taken);
			SavedBlocksChangedEventArgs change = Assert.Single(shown.Changes);
			Assert.Same(block, change.Removed);
			Assert.Equal("New", change.Added!.Name);
			Assert.Equal(["New", "Other"], shown.Designer.SavedBlocks!.Select(each => each.Name));
			Assert.Equal("New", (shown.Focused as ListBoxItem)?.DataContext is ToolboxTileViewModel tile ? tile.Name : null);
		});
	}

	[Fact]
	public async Task GivenABlocksTileWhenDeleteIsPressedThenItIsAskedFirstWithCancelFocused()
	{
		SavedBlock block = SavedBlocksTests.Block("Mine");

		await this.InWindow([block], async shown =>
		{
			// Act: Enter alone cancels, then Delete is chosen
			int elements = ((PanelElement)shown.Designer.ViewModel.Document.Content).Items.Count;
			await shown.FocusTileAsync("Mine");
			await shown.PressAsync(Key.Delete, PhysicalKey.Delete);
			bool asked = shown.Prompt.IsOpen;
			await shown.PressAsync(Key.Enter, PhysicalKey.Enter);
			int kept = shown.Designer.SavedBlocks!.Count;
			await shown.PressAsync(Key.Delete, PhysicalKey.Delete);
			shown.InPrompt<Button>(DesignerStrings.BlockDelete).Command!.Execute(null);
			await Shown.SettleAsync();

			// Assert
			Assert.True(asked);
			Assert.Equal(1, kept);
			SavedBlocksChangedEventArgs change = Assert.Single(shown.Changes);
			Assert.Null(change.Added);
			Assert.Same(block, change.Removed);
			Assert.Empty(shown.Designer.SavedBlocks!);
			Assert.Equal(elements, ((PanelElement)shown.Designer.ViewModel.Document.Content).Items.Count);
		});
	}

	[Fact]
	public async Task GivenAPromptWhenEscIsPressedThenItClosesAndNothingIsSaved()
	{
		await this.InWindow([], async shown =>
		{
			// Act
			shown.Designer.ViewModel.SaveAsBlockCommand.Execute(null);
			await Shown.SettleAsync();
			bool open = shown.Prompt.IsOpen;
			await shown.PressAsync(Key.Escape, PhysicalKey.Escape);

			// Assert
			Assert.True(open);
			Assert.False(shown.Prompt.IsOpen);
			Assert.Null(shown.Designer.ViewModel.BlockPrompt);
			Assert.Empty(shown.Changes);
			Assert.Equal(SavedBlocksTests.Content.Child(0), shown.Designer.ViewModel.ChosenElements.Single());
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenABlocksTileWhenRightClickedThenItsMenuRenamesAndDeletesUnlessItIsReadOnly(bool isReadOnly)
	{
		SavedBlock block = new SavedBlock("Mine", SavedBlocksTests.Block("Mine").Template) { IsReadOnly = isReadOnly };

		await this.InWindow([block], async shown =>
		{
			// Act
			Point at = await shown.TileAsync("Mine");
			shown.Window.MouseDown(at, MouseButton.Right);
			shown.Window.MouseUp(at, MouseButton.Right);
			await Shown.SettleAsync();
			ContextMenu? menu = shown.Designer.BlockMenuForTests;
			(string?, bool)[]? items = menu?.Items.OfType<MenuItem>().Select(item => (item.Header as string, item.IsEffectivelyEnabled)).ToArray();
			bool open = menu?.IsOpen == true;
			menu?.Close();
			await shown.FocusTileAsync("Mine");
			await shown.PressAsync(Key.Delete, PhysicalKey.Delete);

			// Assert
			Assert.True(open);
			Assert.Equal([(DesignerStrings.MenuRenameBlock, !isReadOnly), (DesignerStrings.MenuDeleteBlock, !isReadOnly)], items!);
			Assert.Equal(!isReadOnly, shown.Prompt.IsOpen);

			if (isReadOnly)
			{
				Assert.Equal(DesignerStrings.FormatBlockReadOnly("Mine"), shown.Designer.ViewModel.Canvas.Status);
			}
		});
	}

	[Fact]
	public async Task GivenABlockWhenItsTileIsDraggedOntoThePagesThenItIsPutThereAndThePagesHaveTheFocus()
	{
		await this.InWindow([SavedBlocksTests.Block("Mine")], async shown =>
		{
			// Act
			Point tile = await shown.TileAsync("Mine");
			Rect second = shown.Place(1);
			Point to = shown.Pages.TranslatePoint(new Point(second.X + 5, second.Bottom - 1), shown.Window)!.Value;
			shown.Window.MouseDown(tile, MouseButton.Left);
			shown.Window.MouseMove(new Point(tile.X + 10, tile.Y));
			shown.Window.MouseMove(to);
			Dispatcher.UIThread.RunJobs();
			shown.Window.MouseUp(to, MouseButton.Left);
			await Shown.SettleAsync();

			// Assert
			Assert.Equal(["First", "Second", "Saved words"], shown.Texts());
			Assert.Null(shown.Designer.ViewModel.Typing);
			Assert.True(shown.Pages.IsFocused);
			Assert.Equal(DesignerStrings.FormatPlaced("Mine"), shown.Designer.ViewModel.Canvas.Status);

			// One step to undo, and the block is still there after it
			shown.Designer.ViewModel.UndoCommand.Execute(null);
			Assert.Equal(["First", "Second"], shown.Texts());
			Assert.Single(shown.Designer.SavedBlocks!);
		});
	}

	[Fact]
	public async Task GivenBlocksWhenTheMenuIsShownThenItInsertsThemUnderTheirNamesAsTheyChange()
	{
		await this.InWindow([SavedBlocksTests.Block("b_side"), SavedBlocksTests.Block("A side")], shown =>
		{
			// Act
			MenuItem before = shown.Yours(DesignerStrings.MenuInsertBefore);
			(object?[] headers, bool visible) = (before.Items.OfType<MenuItem>().Select(item => item.Header).ToArray(), before.IsVisible);
			MenuItem first = (MenuItem)before.Items[0]!;
			first.Command!.Execute(first.CommandParameter);
			shown.Designer.SavedBlocks = [];

			// Assert
			Assert.True(visible);
			Assert.Equal(["A side", "b__side"], headers);
			Assert.Equal(["Saved words", "First", "Second"], shown.Texts());
			Assert.False(before.IsVisible);

			return Task.CompletedTask;
		});
	}

	[Fact]
	public async Task GivenABlockPickedUpWhenTheApplicationTakesItAwayThenItIsPutDown()
	{
		await this.InWindow([SavedBlocksTests.Block("Mine")], async shown =>
		{
			// Act
			Point at = await shown.TileAsync("Mine");
			shown.Window.MouseDown(at, MouseButton.Left);
			shown.Window.MouseUp(at, MouseButton.Left);
			SavedBlock? held = shown.Designer.ViewModel.Held?.Saved;
			shown.Designer.SavedBlocks = null;

			// Assert
			Assert.Equal("Mine", held?.Name);
			Assert.Null(shown.Designer.ViewModel.Held);
			Assert.DoesNotContain(shown.Designer.ViewModel.Toolbox.Tiles, tile => tile.Saved is not null);
			Assert.Empty(shown.Changes);
		});
	}

	[Fact]
	public async Task GivenAListWhenItIsSetThenItIsCopiedAndOneWithTwoOfANameIsRefused()
	{
		await this.InWindow([], shown =>
		{
			// Arrange
			List<SavedBlock> given = [SavedBlocksTests.Block("One")];

			// Act
			shown.Designer.SavedBlocks = given;
			given.Add(SavedBlocksTests.Block("Two"));
			ArgumentException twice = Assert.Throws<ArgumentException>(() => shown.Designer.SavedBlocks = [SavedBlocksTests.Block("Same"), SavedBlocksTests.Block("SAME")]);
			Assert.Throws<ArgumentException>(() => shown.Designer.SavedBlocks = [null!]);

			// Assert
			Assert.Contains("SAME", twice.Message, StringComparison.Ordinal);
			Assert.Equal("One", Assert.Single(shown.Designer.SavedBlocks!).Name);
			Assert.Empty(shown.Changes);

			return Task.CompletedTask;
		});
	}

	[Theory]
	[InlineData("")]
	[InlineData("  ")]
	public void GivenABlankNameWhenABlockIsMadeThenItIsRefused(string name)
	{
		// Arrange
		DocumentTemplate template = SavedBlocksTests.Block("Any").Template;

		// Act and assert
		Assert.Throws<ArgumentException>(() => new SavedBlock(name, template));
	}

	private static SavedBlock Block(string name)
	{
		return new SavedBlock(name, new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = NewElements.Text("Saved words") }.ToTemplate());
	}

	private Task<bool> InWindow(IReadOnlyList<SavedBlock>? blocks, Func<Shown, Task> test)
	{
		return headless.Session.Dispatch(
			async () =>
			{
				DocumentDesigner designer = new DocumentDesigner { SavedBlocks = blocks };
				designer.Open(new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([NewElements.Text("First"), NewElements.Text("Second")]) }.ToTemplate());
				Window window = new Window { Width = 1200, Height = 900, Content = designer };
				window.Show();
				designer.ViewModel.Choose(SavedBlocksTests.Content.Child(0));
				Shown shown = new Shown(window, designer);

				for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
				{
					Dispatcher.UIThread.RunJobs();
					await Task.Delay(20).ConfigureAwait(true);
				}

				await Shown.SettleAsync().ConfigureAwait(true);

				try
				{
					await test(shown).ConfigureAwait(true);
				}
				finally
				{
					window.Close();
				}

				return true;
			},
			TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// A designer in a window, and what its application is told.
	/// </summary>
	private sealed class Shown
	{
		public Shown(Window window, DocumentDesigner designer)
		{
			this.Window = window;
			this.Designer = designer;
			this.Pages = designer.GetVisualDescendants().OfType<PageCanvas>().Single();
			designer.SavedBlocksChanged += (sender, e) =>
			{
				Assert.Same(designer, sender);
				this.Changes.Add(e);
			};
		}

		public Window Window { get; }

		public DocumentDesigner Designer { get; }

		public PageCanvas Pages { get; }

		public List<SavedBlocksChangedEventArgs> Changes { get; } = [];

		public object? Focused
		{
			get
			{
				return this.Window.FocusManager!.GetFocusedElement();
			}
		}

		public Flyout Prompt
		{
			get
			{
				return (Flyout)FlyoutBase.GetAttachedFlyout(this.Designer.ToolboxListForTests)!;
			}
		}

		public MenuItem SaveItem
		{
			get
			{
				return this.Designer.ElementMenuForTests.Items.OfType<MenuItem>().Single(item => Equals(item.Header, DesignerStrings.MenuSaveAsBlock));
			}
		}

		public MenuItem Yours(string insert)
		{
			return this.Designer.ElementMenuForTests.Items.OfType<MenuItem>().Single(item => Equals(item.Header, insert))
				.Items.OfType<MenuItem>().Single(item => Equals(item.Header, DesignerStrings.ToolboxGroupSaved));
		}

		public T InPrompt<T>(string? content = null)
			where T : Control
		{
			return ((Control)this.Prompt.Content!).GetVisualDescendants().OfType<T>().First(control => content is null || Equals((control as Button)?.Content, content));
		}

		public string[] Texts()
		{
			return ((PanelElement)this.Designer.ViewModel.Document.Content).Items.Select(item => TextRuns.Format(((TextElement)item.Content).Runs)).ToArray();
		}

		public Rect Place(int index)
		{
			this.Designer.ViewModel.Choose(SavedBlocksTests.Content.Child(index));
			Dispatcher.UIThread.RunJobs();

			return this.Pages.SelectedPlace()!.Value;
		}

		public async Task<Point> TileAsync(string name)
		{
			ListBox list = this.Designer.ToolboxListForTests;
			ToolboxTileViewModel tile = this.Designer.ViewModel.Toolbox.Tiles.Single(found => found.Saved?.Name == name);
			list.ScrollIntoView(tile);
			await Shown.SettleAsync().ConfigureAwait(true);
			Control item = list.ContainerFromItem(tile)!;

			return item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height - 6), this.Window)!.Value;
		}

		public async Task FocusTileAsync(string name)
		{
			await this.TileAsync(name).ConfigureAwait(true);
			ToolboxTileViewModel tile = this.Designer.ViewModel.Toolbox.Tiles.Single(found => found.Saved?.Name == name);
			this.Designer.ViewModel.Toolbox.SelectedTile = tile;
			this.Designer.ToolboxListForTests.ContainerFromItem(tile)!.Focus(NavigationMethod.Directional);
			await Shown.SettleAsync().ConfigureAwait(true);
		}

		public async Task PressAsync(Key key, PhysicalKey physical)
		{
			// In whichever window or popup has the focus
			TopLevel top = this.Focused is Visual focused ? TopLevel.GetTopLevel(focused)! : this.Window;
			top.KeyPress(key, RawInputModifiers.None, physical, null);
			top.KeyRelease(key, RawInputModifiers.None, physical, null);
			await Shown.SettleAsync().ConfigureAwait(true);
		}

		public static async Task SettleAsync()
		{
			for (int turn = 0; turn < 3; turn++)
			{
				Dispatcher.UIThread.RunJobs();
				await Task.Delay(10).ConfigureAwait(true);
			}

			Dispatcher.UIThread.RunJobs();
		}
	}
}
