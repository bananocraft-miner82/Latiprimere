using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// Choosing several elements with the mouse and the keyboard, on the pages and in the outline, in a window (ADR 0081
/// as amended on 2026-12-26).
/// </summary>
public sealed class ChoosingSeveralTests(HeadlessSessionFixture headless)
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Theory]
	[InlineData(RawInputModifiers.Control)]
	[InlineData(RawInputModifiers.Shift)]
	public async Task GivenATextChosenWhenOthersAreClickedWithAKeyHeldThenTheyAreAddedAndTakenOut(RawInputModifiers keys)
	{
		await this.InWindow(ChoosingSeveralTests.Texts(4), shown =>
		{
			// Act
			shown.Click(shown.On(0), RawInputModifiers.None);
			shown.Click(shown.On(2), keys);
			shown.Click(shown.On(3), keys);
			IReadOnlyList<ElementPath> three = shown.Chosen;
			shown.Click(shown.On(2), keys);

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(0, 2, 3), three);
			Assert.Equal(ChoosingSeveralTests.At(0, 3), shown.Chosen);
			Assert.False(shown.Designer.ViewModel.UndoCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenSeveralChosenWhenOneIsClickedThenOnlyItIsChosen()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(3), shown =>
		{
			// Arrange
			shown.Designer.ViewModel.ChooseAll(ChoosingSeveralTests.At(0, 1, 2), add: false);

			// Act
			shown.Click(shown.On(1), RawInputModifiers.None);

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(1), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenBlankSpaceWhenARectangleIsDraggedFromItThenTheTextsItTouchesAreChosen()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(4), shown =>
		{
			// Arrange: round only the words, as the texts are as wide as the page
			shown.Click(shown.On(0), RawInputModifiers.None);
			Rect second = shown.Place(1);
			Rect last = shown.Place(3);

			// Act
			shown.Drag(new Point(last.X + 40, last.Bottom + 60), new Point(last.X - 4, second.Bottom + 2), RawInputModifiers.None);

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(2, 3), shown.Chosen);
			Assert.False(shown.Designer.ViewModel.UndoCommand.CanExecute(null));
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAPanelWhenARectangleIsPartlyOrWhollyRoundItThenItsItemsOrThePanelAreChosen(bool whole)
	{
		// Arrange: a row of two, sized to be narrower than the page
		PanelElement row = new PanelElement { Mode = PanelMode.StackHorizontally, Items = [new PanelItem { Content = SampleDocuments.Text("A") }, new PanelItem { Content = SampleDocuments.Text("B") }] };
		DesignDocument document = ChoosingSeveralTests.Texts(1) with { Content = PanelElement.Stacked([row, SampleDocuments.Text("C")]) with { Spacing = Length.FromMillimeters(10) } };

		await this.InWindow(document, shown =>
		{
			Rect place = shown.Place(0);

			// Act: from between the row and the text, past the row's top, and past its left or not
			shown.Drag(new Point(place.Right + 3, place.Bottom + 6), new Point(whole ? place.X - 3 : place.X + 3, place.Y - 3), RawInputModifiers.None);

			// Assert
			ElementPath path = ChoosingSeveralTests.Content.Child(0);
			Assert.Equal(whole ? [path] : [path.Child(0), path.Child(1)], shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenATextChosenWhenARectangleRoundNothingIsDrawnThenTheBlankSpaceIsChosenAsByAClick()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(2), shown =>
		{
			// Arrange
			shown.Click(shown.On(0), RawInputModifiers.None);
			Rect last = shown.Place(1);

			// Act
			shown.Drag(new Point(last.X + 40, last.Bottom + 40), new Point(last.X + 90, last.Bottom + 90), RawInputModifiers.None);

			// Assert
			Assert.Equal([ChoosingSeveralTests.Content], shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenShiftWhenDraggedFromAnElementThenARectangleAddsAndNothingMoves()
	{
		await this.InWindow(ChoosingSeveralTests.Placed(), shown =>
		{
			// Arrange: three boxes in a line, and the first chosen
			shown.Click(shown.On(0), RawInputModifiers.None);
			DesignDocument before = shown.Designer.ViewModel.Document;
			Rect second = shown.Place(1);
			Rect third = shown.Place(2);

			// Act: from in the first box, round the other two
			shown.Drag(new Point(shown.Place(0).Right - 8, second.Y - 6), new Point(third.Right + 6, third.Bottom + 6), RawInputModifiers.Shift);

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(0, 1, 2), shown.Chosen);
			Assert.Same(before, shown.Designer.ViewModel.Document);
		});
	}

	[Fact]
	public async Task GivenEscWhenARectangleIsDrawnThenWhatWasChosenStays()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(3), shown =>
		{
			// Arrange
			shown.Click(shown.On(0), RawInputModifiers.None);
			Rect last = shown.Place(2);
			Point from = shown.ToWindow(new Point(last.X + 2, last.Bottom + 60));
			Point to = shown.ToWindow(new Point(last.X + 40, last.Y + 2));

			// Act
			shown.Window.MouseDown(from, MouseButton.Left, RawInputModifiers.Shift);
			shown.Window.MouseMove(to, RawInputModifiers.Shift);
			shown.Press(Key.Escape, PhysicalKey.Escape, RawInputModifiers.None);
			shown.Window.MouseUp(to, MouseButton.Left, RawInputModifiers.Shift);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(0), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenPlacedItemsChosenWhenOneIsDraggedThenAllMoveAsFarAndStayChosen()
	{
		await this.InWindow(ChoosingSeveralTests.Placed(), shown =>
		{
			// Arrange
			shown.Designer.ViewModel.ChooseAll(ChoosingSeveralTests.At(0, 1), add: false);
			Dispatcher.UIThread.RunJobs();
			(double X, double Y)[] before = ChoosingSeveralTests.Places(shown);

			// Act: snapping off
			Point from = shown.Place(0).Center;
			shown.Drag(from, from + new Vector(30, 50), RawInputModifiers.Alt);
			(double X, double Y)[] after = ChoosingSeveralTests.Places(shown);
			shown.Designer.ViewModel.UndoCommand.Execute(null);

			// Assert
			Assert.True(after[0].X > before[0].X && after[0].Y > before[0].Y);
			Assert.Equal(after[0].X - before[0].X, after[1].X - before[1].X, 6);
			Assert.Equal(after[0].Y - before[0].Y, after[1].Y - before[1].Y, 6);
			Assert.Equal(before[2], after[2]);
			Assert.Equal(before, ChoosingSeveralTests.Places(shown));
			Assert.Equal(ChoosingSeveralTests.At(0, 1), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenPlacedItemsChosenWhenAnArrowKeyIsPressedThenAllMove()
	{
		await this.InWindow(ChoosingSeveralTests.Placed(), shown =>
		{
			// Arrange
			shown.Click(shown.On(0), RawInputModifiers.None);
			shown.Click(shown.On(2), RawInputModifiers.Control);
			(double X, double Y)[] before = ChoosingSeveralTests.Places(shown);

			// Act
			shown.Press(Key.Right, PhysicalKey.ArrowRight, RawInputModifiers.None);

			// Assert
			(double X, double Y)[] after = ChoosingSeveralTests.Places(shown);
			Assert.Equal([0.5, 0, 0.5], after.Zip(before, (now, then) => Math.Round(now.X - then.X, 3)));
		});
	}

	[Fact]
	public async Task GivenTextsChosenWhenOneIsDraggedBelowTheOthersThenAllGoThere()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(4), shown =>
		{
			// Arrange
			shown.Click(shown.On(0), RawInputModifiers.None);
			shown.Click(shown.On(2), RawInputModifiers.Control);
			Rect last = shown.Place(3);

			// Act
			shown.Drag(shown.On(2), new Point(last.X + 6, last.Bottom - 2), RawInputModifiers.None);

			// Assert
			Assert.Equal("1302", ChoosingSeveralTests.Read(shown));
			Assert.Equal(ChoosingSeveralTests.At(2, 3), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenAnotherChosenWhenATextIsDraggedWithCtrlThenOnlyThatTextIsCopied()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(3), shown =>
		{
			// Arrange
			shown.Click(shown.On(0), RawInputModifiers.None);
			Rect last = shown.Place(2);

			// Act
			shown.Drag(shown.On(1), new Point(last.X + 6, last.Bottom - 2), RawInputModifiers.Control);

			// Assert
			Assert.Equal("0121", ChoosingSeveralTests.Read(shown));
		});
	}

	[Fact]
	public async Task GivenSeveralChosenWhenOneIsRightClickedThenTheyStayChosen()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(3), shown =>
		{
			// Arrange
			shown.Designer.ViewModel.ChooseAll(ChoosingSeveralTests.At(0, 1), add: false);
			Dispatcher.UIThread.RunJobs();

			// Act
			shown.Window.MouseDown(shown.ToWindow(shown.On(0)), MouseButton.Right);
			IReadOnlyList<ElementPath> onOne = shown.Chosen;
			shown.Window.MouseDown(shown.ToWindow(shown.On(2)), MouseButton.Right);

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(0, 1), onOne);
			Assert.Equal(ChoosingSeveralTests.At(2), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenTheOutlineWhenItemsAreClickedWithCtrlAndShiftThenTheyAreShownChosenThereAndOnThePages()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(5), shown =>
		{
			// Act: 1 alone, Shift to 3, then 4 added
			shown.ClickOutline(1, RawInputModifiers.None);
			shown.ClickOutline(3, RawInputModifiers.Shift);
			IReadOnlyList<ElementPath> range = shown.Chosen;
			shown.ClickOutline(4, RawInputModifiers.Control);
			shown.ClickOutline(2, RawInputModifiers.Control);

			// Assert
			Assert.Equal(ChoosingSeveralTests.At(1, 2, 3), range);
			Assert.Equal(ChoosingSeveralTests.At(1, 3, 4), shown.Chosen);
			Assert.Equal([1, 3, 4], shown.MarkedInOutline());
			shown.ClickOutline(3, RawInputModifiers.None);
			Assert.Equal([3], shown.MarkedInOutline());
		});
	}

	[Fact]
	public async Task GivenTheOutlineWhenShiftAndAnArrowAreUsedThenTheRangeGrowsAndAPlainArrowGoesOnFromThere()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(5), shown =>
		{
			// Act
			shown.ClickOutline(1, RawInputModifiers.None);
			shown.Press(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Shift);
			shown.Press(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.Shift);
			int[] range = shown.MarkedInOutline();
			shown.Press(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None);

			// Assert
			Assert.Equal([1, 2, 3], range);
			Assert.Equal([4], shown.MarkedInOutline());
			Assert.Equal(ChoosingSeveralTests.At(4), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenSeveralInTheOutlineWhenOneIsDraggedThenAllMove()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(4), shown =>
		{
			// Arrange
			shown.ClickOutline(0, RawInputModifiers.None);
			shown.ClickOutline(1, RawInputModifiers.Control);
			Point from = shown.InOutline(0, 0.5);
			Point to = shown.InOutline(3, 0.9);

			// Act
			shown.Window.MouseDown(from, MouseButton.Left);
			shown.Window.MouseMove(from + new Vector(0, 10));
			shown.Window.MouseMove(to);
			shown.Window.MouseUp(to, MouseButton.Left);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Equal("2301", ChoosingSeveralTests.Read(shown));
			Assert.Equal([2, 3], shown.MarkedInOutline());
		});
	}

	[Fact]
	public async Task GivenCtrlAOnThePagesAndDeleteWhenUndoneThenAllAreBackAndChosen()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(3), shown =>
		{
			// Act
			shown.Click(shown.On(1), RawInputModifiers.None);
			shown.Press(Key.A, PhysicalKey.A, RawInputModifiers.Control);
			int[] all = shown.MarkedInOutline();
			shown.Press(Key.Delete, PhysicalKey.Delete, RawInputModifiers.None);
			string left = ChoosingSeveralTests.Read(shown);
			shown.Press(Key.Z, PhysicalKey.Z, RawInputModifiers.Control);

			// Assert
			Assert.Equal([0, 1, 2], all);
			Assert.Empty(left);
			Assert.Equal("012", ChoosingSeveralTests.Read(shown));
			Assert.Equal([0, 1, 2], shown.MarkedInOutline());
		});
	}

	[Fact]
	public async Task GivenTextsWithDifferentStylesWhenTheirSharedPropertiesAreUsedThenTheBoxesFollow()
	{
		TextStyle large = new TextStyle { IsBold = true }.WithSize(24);
		TextElement second = SampleDocuments.Text("1");
		DesignDocument document = ChoosingSeveralTests.Texts(1) with
		{
			Content = PanelElement.Stacked([SampleDocuments.Text("0"), second with { Runs = [second.Runs[0] with { Style = large }] }]),
		};

		await this.InWindow(document, shown =>
		{
			// Arrange
			shown.Designer.ViewModel.ChooseAll(ChoosingSeveralTests.At(0, 1), add: false);
			Dispatcher.UIThread.RunJobs();
			CheckBox bold = shown.Property<CheckBox>(DesignerStrings.PropertyBold);
			TextBox size = shown.Property<TextBox>(DesignerStrings.PropertySize);
			(bool? mixed, string? placeholder) = (bold.IsChecked, size.PlaceholderText);

			// Act
			bold.BringIntoView();
			Dispatcher.UIThread.RunJobs();
			Point at = bold.TranslatePoint(new Point(10, bold.Bounds.Height / 2), shown.Window)!.Value;
			shown.Window.MouseDown(at, MouseButton.Left);
			shown.Window.MouseUp(at, MouseButton.Left);
			Dispatcher.UIThread.RunJobs();
			size.Focus();
			shown.Window.KeyTextInput("15");
			shown.Press(Key.Enter, PhysicalKey.Enter, RawInputModifiers.None);

			// Assert: the same boxes, with the focus kept
			TextStyle[] styles = ((PanelElement)shown.Designer.ViewModel.Document.Content).Items.Select(item => ((TextElement)item.Content).Runs[0].Style!).ToArray();
			Assert.Null(mixed);
			Assert.Equal(DesignerStrings.SeveralValues, placeholder);
			Assert.True(bold.IsChecked);
			Assert.Equal("15", size.Text);
			Assert.True(size.IsFocused);
			Assert.Null(size.PlaceholderText);
			Assert.All(styles, style => Assert.Equal((true, 15), (style.IsBold, style.Size)));
			Assert.Equal(ChoosingSeveralTests.At(0, 1), shown.Chosen);
		});
	}

	[Fact]
	public async Task GivenWidthsThatDifferWhenDeleteAndEnterArePressedThenTheyAreTakenAwayAndNothingIsDeleted()
	{
		await this.InWindow(ChoosingSeveralTests.Texts(1) with { Content = PanelElement.Stacked([ChoosingSeveralTests.Sized(40), ChoosingSeveralTests.Sized(60)]) }, shown =>
		{
			// Arrange
			shown.Designer.ViewModel.ChooseAll(ChoosingSeveralTests.At(0, 1), add: false);
			Dispatcher.UIThread.RunJobs();
			shown.Property<TextBox>(DesignerStrings.PropertyWidth).Focus();

			// Act
			shown.Press(Key.Delete, PhysicalKey.Delete, RawInputModifiers.None);
			shown.Press(Key.Enter, PhysicalKey.Enter, RawInputModifiers.None);

			// Assert
			PanelElement content = (PanelElement)shown.Designer.ViewModel.Document.Content;
			Assert.Equal(2, content.Items.Count);
			Assert.All(content.Items, item => Assert.IsType<TextElement>(item.Content));
		});
	}

	private static SizeElement Sized(double width)
	{
		return new SizeElement { Width = Length.FromMillimeters(width), Content = SampleDocuments.Text("S") };
	}

	private static ElementPath[] At(params int[] indexes)
	{
		return indexes.Select(index => ChoosingSeveralTests.Content.Child(index)).ToArray();
	}

	private static DesignDocument Texts(int count)
	{
		return new DesignDocument
		{
			Page    = PageSettings.For(MediaSize.A4),
			Content = PanelElement.Stacked(Enumerable.Range(0, count).Select(index => (DocumentElement)SampleDocuments.Text(index.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray()) with { Spacing = Length.FromMillimeters(4) }
		};
	}

	private static DesignDocument Placed()
	{
		// A tall box, then two small ones to its right
		static PanelItem box(double x, double y, double width, double height)
		{
			return new PanelItem
			{
				X       = Length.FromMillimeters(x),
				Y       = Length.FromMillimeters(y),
				Width   = ItemWidth.Fixed(Length.FromMillimeters(width)),
				Height  = Length.FromMillimeters(height),
				Content = new BoxElement { Stroke = Color.Black }
			};
		}

		return new DesignDocument
		{
			Page    = PageSettings.For(MediaSize.A4),
			Content = new PanelElement { Mode = PanelMode.Absolute, Items = [box(10, 10, 30, 40), box(50, 20, 20, 10), box(80, 20, 20, 10)] }
		};
	}

	private static (double X, double Y)[] Places(Shown shown)
	{
		return ((PanelElement)shown.Designer.ViewModel.Document.Content).Items.Select(item => (item.X!.Value.Millimeters, item.Y!.Value.Millimeters)).ToArray();
	}

	private static string Read(Shown shown)
	{
		return string.Concat(((PanelElement)shown.Designer.ViewModel.Document.Content).Items.Select(item => ((PlainTextRun)((TextElement)item.Content).Runs[0]).Text));
	}

	private async Task InWindow(DesignDocument document, Action<Shown> test)
	{
		await headless.Session.Dispatch(
			async () =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 800 };
				window.Show();
				designer.ViewModel.Open(document);

				for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
				{
					Dispatcher.UIThread.RunJobs();
					await Task.Delay(20).ConfigureAwait(true);
				}

				Dispatcher.UIThread.RunJobs();

				try
				{
					test(new Shown(window, designer));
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
	/// A designer in a window, with the content's elements found on the pages and in the outline.
	/// </summary>
	private sealed class Shown(Window window, DocumentDesigner designer)
	{
		private readonly PageCanvas canvas = designer.GetVisualDescendants().OfType<PageCanvas>().Single();

		public Window Window { get; } = window;

		public DocumentDesigner Designer { get; } = designer;

		public TreeView Outline { get; } = designer.FindControl<TreeView>("OutlineTree")!;

		public IReadOnlyList<ElementPath> Chosen
		{
			get
			{
				return this.Designer.ViewModel.ChosenElements;
			}
		}

		public Rect Place(int index)
		{
			CanvasViewModel pages = this.Designer.ViewModel.Canvas;
			Rect page = PageCanvas.PlacePages(pages.Pages, pages.Zoom, this.canvas.Bounds.Width)[0];
			double scale = pages.Zoom * CanvasViewModel.PixelsPerPoint;
			Latiprimere.Documents.Designer.Canvas.ElementBox box = pages.Pages[0].Boxes.First(found => found.Path.Equals(ChoosingSeveralTests.Content.Child(index)));

			return new Rect(page.X + (box.X * scale), page.Y + (box.Y * scale), box.Width * scale, box.Height * scale);
		}

		public Point On(int index)
		{
			Rect place = this.Place(index);

			return new Point(place.X + 6, place.Center.Y);
		}

		public Point ToWindow(Point point)
		{
			return this.canvas.TranslatePoint(point, this.Window)!.Value;
		}

		public void Click(Point point, RawInputModifiers keys)
		{
			this.Window.MouseDown(this.ToWindow(point), MouseButton.Left, keys);
			this.Window.MouseUp(this.ToWindow(point), MouseButton.Left, keys);
			Dispatcher.UIThread.RunJobs();
		}

		public void Drag(Point from, Point to, RawInputModifiers keys)
		{
			this.Window.MouseDown(this.ToWindow(from), MouseButton.Left, keys);
			this.Window.MouseMove(this.ToWindow(from + new Vector(0, 5)), keys);
			this.Window.MouseMove(this.ToWindow(new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2)), keys);
			this.Window.MouseMove(this.ToWindow(to), keys);
			this.Window.MouseUp(this.ToWindow(to), MouseButton.Left, keys);
			Dispatcher.UIThread.RunJobs();
		}

		public void Press(Key key, PhysicalKey physical, RawInputModifiers keys)
		{
			this.Window.KeyPress(key, keys, physical, null);
			this.Window.KeyRelease(key, keys, physical, null);
			Dispatcher.UIThread.RunJobs();
		}

		public T Property<T>(string name)
			where T : Control
		{
			return this.Designer.GetVisualDescendants().OfType<T>().First(control => Avalonia.Automation.AutomationProperties.GetName(control) == name);
		}

		public Point InOutline(int index, double down)
		{
			Border border = this.Item(index).GetVisualDescendants().OfType<Border>().First(found => found.Classes.Contains("outlineItem"));

			return border.TranslatePoint(new Point(10, border.Bounds.Height * down), this.Window)!.Value;
		}

		public void ClickOutline(int index, RawInputModifiers keys)
		{
			Point at = this.InOutline(index, 0.5);
			this.Window.MouseDown(at, MouseButton.Left, keys);
			this.Window.MouseUp(at, MouseButton.Left, keys);
			Dispatcher.UIThread.RunJobs();
		}

		public int[] MarkedInOutline()
		{
			return this.Outline.GetVisualDescendants().OfType<TreeViewItem>().Where(item => item.IsSelected)
				.Select(item => ((OutlineNodeViewModel)item.DataContext!).Target.Path!.Indexes[^1]).Order().ToArray();
		}

		private TreeViewItem Item(int index)
		{
			OutlineTarget target = OutlineTarget.Element(ChoosingSeveralTests.Content.Child(index));

			return this.Outline.GetVisualDescendants().OfType<TreeViewItem>().Single(item => item.DataContext is OutlineNodeViewModel node && node.Target == target);
		}
	}
}
