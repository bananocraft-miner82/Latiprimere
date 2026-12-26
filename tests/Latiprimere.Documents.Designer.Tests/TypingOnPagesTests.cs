using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.Typing;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// Typing in a text on the pages with the mouse and the keyboard, in a window (ADR 0081 as amended on 2026-12-26,
/// step 5).
/// </summary>
public sealed class TypingOnPagesTests(HeadlessSessionFixture headless)
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public async Task GivenATextWhenDoubleClickedAndTypedInThenTheLettersGoWhereItWasClicked()
	{
		await this.InWindow(async shown =>
		{
			// Act: at the left of the first letter
			await shown.DoubleClickAsync(0, 1);
			TypingBox? box = shown.Box;
			int? caret = box?.CaretIndex;
			bool focused = box?.IsFocused == true;
			shown.Window.KeyTextInput("My ");
			await shown.PressAsync(Key.Escape, PhysicalKey.Escape, RawInputModifiers.None);

			// Assert
			Assert.Equal(0, caret);
			Assert.True(focused);
			Assert.Equal("My first text", shown.Read(0));
			Assert.Null(shown.Designer.ViewModel.Typing);
			Assert.True(shown.Pages.IsFocused);
			Assert.Equal(TypingOnPagesTests.Content.Child(0), shown.Designer.ViewModel.ChosenElements.Single());
		});
	}

	[Fact]
	public async Task GivenATextBoxWhenShownThenItsWordsAreWhereThePagePrintsThem()
	{
		await this.InWindow(async shown =>
		{
			// Act
			await shown.DoubleClickAsync(0, 1);
			TypingBox box = shown.Box!;
			Rect place = shown.Place(0);

			// Assert: at the text's top left, and as tall as it, to a pixel
			Point at = box.TranslatePoint(default, shown.Pages)!.Value;
			Assert.Equal(place.X, at.X, 1.0);
			Assert.Equal(place.Y, at.Y, 1.0);
			Assert.Equal(place.Height, box.Words!.TextLayout.Height, 1.0);
			Assert.Equal(place.Width, box.Bounds.Width, 1.5);
		});
	}

	[Fact]
	public async Task GivenATextTypedInWhenElsewhereIsClickedThenItIsFinishedAndThatIsChosen()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Window.KeyTextInput("X");

			// Act: clear of the bar, which is just below the first text for want of room above it
			Rect other = shown.Place(1);
			await shown.ClickAsync(new Point(other.X + 6, other.Center.Y));

			// Assert
			Assert.Null(shown.Designer.ViewModel.Typing);
			Assert.Equal("Xfirst text", shown.Read(0));
			Assert.Equal(TypingOnPagesTests.Content.Child(1), shown.Designer.ViewModel.ChosenElements.Single());
		});
	}

	[Fact]
	public async Task GivenATextChosenWhenEnterIsPressedThenTabGoesThroughTheTextsAndFinishesAfterTheLast()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			Rect first = shown.Place(0);
			await shown.ClickAsync(new Point(first.X + 6, first.Center.Y));

			// Act
			await shown.PressAsync(Key.Enter, PhysicalKey.Enter, RawInputModifiers.None);
			string? opened = shown.Box?.Text;
			int? end = shown.Box?.CaretIndex;
			await shown.PressAsync(Key.Tab, PhysicalKey.Tab, RawInputModifiers.None);
			string? second = shown.Box?.Text;
			string? selected = shown.Box?.SelectedText;
			await shown.PressAsync(Key.Tab, PhysicalKey.Tab, RawInputModifiers.Shift);
			string? back = shown.Box?.Text;
			await shown.PressAsync(Key.Tab, PhysicalKey.Tab, RawInputModifiers.None);
			await shown.PressAsync(Key.Tab, PhysicalKey.Tab, RawInputModifiers.None);

			// Assert
			Assert.Equal("first text", opened);
			Assert.Equal(10, end);
			Assert.Equal("second text", second);
			Assert.Equal("second text", selected);
			Assert.Equal("first text", back);
			Assert.Null(shown.Designer.ViewModel.Typing);
			Assert.False(shown.Designer.ViewModel.UndoCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenWordsSelectedWhenCtrlBIsPressedAndUndoneThenOnlyTheTypingHasChanged()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Box!.SelectionStart = 0;
			shown.Box.SelectionEnd = 5;

			// Act
			await shown.PressAsync(Key.B, PhysicalKey.B, RawInputModifiers.Control);
			TextRun[] bold = shown.Runs(0);
			await shown.PressAsync(Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
			TextRun[] undone = shown.Runs(0);

			// Assert
			Assert.True(bold[0].Style!.IsBold);
			Assert.Equal(2, bold.Length);
			Assert.Single(undone);
			Assert.NotNull(shown.Designer.ViewModel.Typing);
			Assert.Equal((0, 5), (shown.Box.SelectionStart, shown.Box.SelectionEnd));
		});
	}

	[Fact]
	public async Task GivenTheBarWhenASizeIsTypedInItThenTheWordsHaveItAndTypingGoesOn()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Box!.SelectAll();
			TextBox size = shown.InBar<TextBox>(DesignerStrings.PropertySize);

			// Act
			size.Focus();
			size.SelectAll();
			shown.Window.KeyTextInput("18");
			bool typing = shown.Designer.ViewModel.Typing is not null;
			await shown.PressAsync(Key.Enter, PhysicalKey.Enter, RawInputModifiers.None);

			// Assert
			Assert.True(typing);
			Assert.Equal(18, Assert.Single(shown.Runs(0)).Style!.Size);
			Assert.True(shown.Box.IsFocused);
			Assert.Equal(10, shown.Box.SelectedText.Length);
		});
	}

	[Fact]
	public async Task GivenTheBarWhenAFontIsChosenInItsListThenTheWordsHaveItAndTypingGoesOn()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Box!.SelectAll();
			ComboBox fonts = shown.InBar<ComboBox>(DesignerStrings.PropertyFont);

			// Act
			fonts.Focus();
			fonts.IsDropDownOpen = true;
			Dispatcher.UIThread.RunJobs();
			bool open = shown.Designer.ViewModel.Typing is not null;
			fonts.SelectedIndex = fonts.Items.Cast<FontChoice>().ToList().FindIndex(font => font.Name == Latiprimere.Documents.FontFamily.Times.Name);
			fonts.IsDropDownOpen = false;
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.True(open);
			Assert.NotNull(shown.Designer.ViewModel.Typing);
			Assert.Equal(Latiprimere.Documents.FontFamily.Times, Assert.Single(shown.Runs(0)).Style!.Family);
		});
	}

	[Fact]
	public async Task GivenBracesTypedWhenAPropertyIsChosenWithTheKeysThenItIsPutInTheText()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);

			// Act
			shown.Window.KeyTextInput("{");
			shown.Window.KeyTextInput("{");
			Dispatcher.UIThread.RunJobs();
			bool list = shown.Designer.TypingOver.Children.OfType<Avalonia.Controls.Primitives.Popup>().Single().IsOpen;
			await shown.PressAsync(Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None);
			await shown.PressAsync(Key.Enter, PhysicalKey.Enter, RawInputModifiers.None);

			// Assert: the model has none, so the page numbers are offered
			Assert.True(list);
			Assert.Equal("{{$pages}}first text", shown.Box!.Text);
			Assert.Equal(10, shown.Box.CaretIndex);
			Assert.IsType<PageNumberRun>(shown.Runs(0)[0]);
		});
	}

	[Fact]
	public async Task GivenAnInputMethodWhenItComposesThenItsLettersAreShownAtTheCaretAndAreNotTextYet()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			TypingPresenter words = shown.Box!.Words!;
			double before = words.TextLayout.WidthIncludingTrailingWhitespace;

			// Act
			words.PreeditText = "wo";
			Dispatcher.UIThread.RunJobs();
			double composing = words.TextLayout.WidthIncludingTrailingWhitespace;
			Avalonia.Media.TextFormatting.TextRunProperties? first = words.TextLayout.TextLines[0].TextRuns[0].Properties;
			words.PreeditText = null;
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.True(composing > before);
			Assert.NotNull(first!.TextDecorations);
			Assert.Equal(before, words.TextLayout.WidthIncludingTrailingWhitespace, 0.1);
			Assert.Equal("first text", shown.Read(0));
		});
	}

	[Fact]
	public async Task GivenAWindowThatLosesTheFocusWhenItComesBackThenTypingGoesOn()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);

			// Act
			shown.Window.FocusManager?.Focus(null);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.NotNull(shown.Designer.ViewModel.Typing);
		});
	}

	[Fact]
	public async Task GivenATextPressedTwiceWhenTheSecondPressIsDraggedThenItIsMovedAndNotOpened()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			Rect first = shown.Place(0);
			Rect second = shown.Place(1);
			Point from = shown.ToWindow(new Point(first.X + 20, first.Center.Y));
			Point to = shown.ToWindow(new Point(second.X + 20, second.Bottom + 4));

			// Act
			await shown.ClickAsync(new Point(first.X + 20, first.Center.Y));
			shown.Window.MouseDown(from, MouseButton.Left);
			shown.Window.MouseMove(new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2), RawInputModifiers.LeftMouseButton);
			shown.Window.MouseMove(to, RawInputModifiers.LeftMouseButton);
			shown.Window.MouseUp(to, MouseButton.Left);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Null(shown.Designer.ViewModel.Typing);
			Assert.Equal("second text", shown.Read(0));
			Assert.Equal("first text", shown.Read(1));
		});
	}

	[Fact]
	public async Task GivenALetterheadPlacedWhenThePageIsWiderThanTheViewThenTheWordsToTypeOverAreInSight()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			shown.Designer.ViewModel.Canvas.ActualSizeCommand.Execute(null);
			Dispatcher.UIThread.RunJobs();

			// Act
			shown.Designer.ViewModel.InsertNew(NewElementKind.Letterhead);
			await Shown.UntilAsync(() => shown.Box is { Opacity: 1 });
			Dispatcher.UIThread.RunJobs();

			// Assert: from the first letter to the last, right-aligned as they are
			TypingPresenter words = shown.Box!.Words!;
			ScrollViewer view = shown.Pages.FindAncestorOfType<ScrollViewer>()!;
			Rect letters = words.TextLayout.HitTestTextRange(0, shown.Box.Text!.Length).First();
			double left = words.TranslatePoint(letters.TopLeft, view)!.Value.X;
			double right = words.TranslatePoint(letters.TopRight, view)!.Value.X;
			Assert.Equal(DesignerStrings.SampleCompany, shown.Box.SelectedText);
			Assert.True(shown.Pages.Bounds.Width > view.Viewport.Width);
			Assert.InRange(left, 0, view.Viewport.Width);
			Assert.InRange(right, 0, view.Viewport.Width);
		});
	}

	[Fact]
	public async Task GivenTheBarsSizeWhenUndoneWithTheKeysThenOnlyTheSizeIsAndTheWordsTypedStay()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Window.KeyTextInput("My ");
			shown.Box!.SelectAll();
			shown.InBar<TextBox>(DesignerStrings.PropertySize).Focus();
			await shown.PressAsync(Key.Up, PhysicalKey.ArrowUp, RawInputModifiers.None);
			double? stepped = shown.Runs(0)[0].Style?.Size;

			// Act
			await shown.PressAsync(Key.Z, PhysicalKey.Z, RawInputModifiers.Control);
			double? undone = shown.Runs(0)[0].Style?.Size;
			await shown.PressAsync(Key.Y, PhysicalKey.Y, RawInputModifiers.Control);

			// Assert
			Assert.NotNull(stepped);
			Assert.NotEqual(stepped, undone);
			Assert.Equal(stepped, shown.Runs(0)[0].Style?.Size);
			Assert.Equal("My first text", shown.Read(0));
			Assert.NotNull(shown.Designer.ViewModel.Typing);
		});
	}

	[Fact]
	public async Task GivenTheBarsColourWhenPickedThenTheKeysGoToTheWordsAndDeleteTakesThemAlone()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Box!.SelectAll();
			Button swatch = shown.Designer.TypingOver.Bar!.GetVisualDescendants().OfType<Button>().First(button => button.Flyout is not null);
			swatch.Focus();
			swatch.Flyout!.ShowAt(swatch);
			Dispatcher.UIThread.RunJobs();

			// Act
			shown.Designer.ViewModel.Typing!.Color.Picked = Avalonia.Media.Colors.Red;
			swatch.Flyout.Hide();
			Dispatcher.UIThread.RunJobs();
			bool focused = shown.Box.IsFocused;
			await shown.PressAsync(Key.Delete, PhysicalKey.Delete, RawInputModifiers.None);

			// Assert
			Assert.True(focused);
			Assert.Equal(string.Empty, shown.Read(0));
			Assert.Equal("second text", shown.Read(1));
			Assert.Equal(Avalonia.Media.Colors.Red, shown.Designer.ViewModel.Typing!.Color.Picked);
		});
	}

	[Fact]
	public async Task GivenTheFocusOnTheBarWhenDeleteIsPressedThenTheElementStays()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			shown.Designer.TypingOver.Bar!.GetVisualDescendants().OfType<Button>().First(button => button.Flyout is not null).Focus();

			// Act
			await shown.PressAsync(Key.Delete, PhysicalKey.Delete, RawInputModifiers.None);

			// Assert
			Assert.Equal("first text", shown.Read(0));
			Assert.NotNull(shown.Designer.ViewModel.Typing);
		});
	}

	[Fact]
	public async Task GivenTheBarsFontsWhenTheirListClosesThenTheKeysGoToTheWords()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			await shown.DoubleClickAsync(0, 1);
			ComboBox fonts = shown.InBar<ComboBox>(DesignerStrings.PropertyFont);
			fonts.Focus();
			fonts.IsDropDownOpen = true;
			Dispatcher.UIThread.RunJobs();

			// Act
			fonts.IsDropDownOpen = false;
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.True(shown.Box!.IsFocused);
		});
	}

	[Theory]
	[InlineData(Key.Tab, PhysicalKey.Tab)]
	[InlineData(Key.Escape, PhysicalKey.Escape)]
	public async Task GivenASlowPasteWhenTypingIsToMoveOnOrFinishThenItWaitsForTheWords(Key key, PhysicalKey physical)
	{
		await this.InWindow(
			async shown =>
			{
				// Arrange: a property with a default, which only the text pasted into knows
				SlowClipboardText clipboard = new SlowClipboardText();
				await shown.Window.Clipboard!.SetDataAsync(clipboard);
				await shown.DoubleClickAsync(0, 1);
				await shown.PressAsync(Key.V, PhysicalKey.V, RawInputModifiers.Control);

				// Act
				await shown.PressAsync(key, physical, RawInputModifiers.None);
				bool waited = shown.Designer.ViewModel.Typing?.Copy.Path.Equals(TypingOnPagesTests.Content.Child(0)) == true;
				clipboard.Give("Dear ");
				await Shown.UntilAsync(() => shown.Designer.ViewModel.Typing?.Copy.Path.Equals(TypingOnPagesTests.Content.Child(0)) != true);

				// Assert
				Assert.True(waited);
				Assert.Equal("Dear {{Name}}", shown.Read(0));
				Assert.Equal("nobody", Assert.IsType<PlaceholderRun>(shown.Runs(0)[1]).Placeholder.Default);
				Assert.Equal(TypingOnPagesTests.Content.Child(key == Key.Tab ? 1 : 0), shown.Designer.ViewModel.ChosenElements.Single());
				Assert.Equal(key == Key.Tab, shown.Designer.ViewModel.Typing is not null);
			},
			PanelElement.Stacked([new TextElement { Runs = [new PlaceholderRun { Placeholder = Placeholder.For("Name", null, "nobody") }] }, TypingOnPagesTests.Text("second text")]));
	}

	[Fact]
	public async Task GivenASlowPasteWhenTypingHasFinishedByThenThenNothingChangesAndTheStatusLineSaysSo()
	{
		await this.InWindow(async shown =>
		{
			// Arrange
			SlowClipboardText clipboard = new SlowClipboardText();
			await shown.Window.Clipboard!.SetDataAsync(clipboard);
			await shown.DoubleClickAsync(0, 1);
			await shown.PressAsync(Key.V, PhysicalKey.V, RawInputModifiers.Control);
			DesignDocument before = shown.Designer.ViewModel.Document;

			// Act: the second Esc doesn't wait
			await shown.PressAsync(Key.Escape, PhysicalKey.Escape, RawInputModifiers.None);
			await shown.PressAsync(Key.Escape, PhysicalKey.Escape, RawInputModifiers.None);
			bool finished = shown.Designer.ViewModel.Typing is null;
			clipboard.Give("late");
			await Shown.UntilAsync(() => shown.Designer.ViewModel.Canvas.Status == DesignerStrings.TypingPasteMissed);

			// Assert
			Assert.True(finished);
			Assert.Same(before, shown.Designer.ViewModel.Document);
		});
	}

	[Fact]
	public async Task GivenAHeaderOnThreePagesWhenDoubleClickedOnTheLastThenItIsTypedInThere()
	{
		await this.InWindow(
			async shown =>
			{
				// Act
				await shown.DoubleClickOnAsync(2, ElementPath.Root(DesignPart.Header));
				(int Page, ElementBox Box)? opened = shown.Designer.ViewModel.Canvas.TypingBox();
				shown.Window.KeyTextInput("!");
				Dispatcher.UIThread.RunJobs();
				await Shown.UntilAsync(() => shown.Designer.ViewModel.Canvas.TypingBox() is not null);

				// Assert
				Assert.Equal(2, opened?.Page);
				Assert.Equal(2, shown.Designer.ViewModel.Canvas.TypingBox()?.Page);
				Assert.True(shown.Pages.FindAncestorOfType<ScrollViewer>()!.Offset.Y > shown.PageTop(1));
				Assert.Contains("!", TextRuns.Format(((TextElement)shown.Designer.ViewModel.Document.Header!).Runs), StringComparison.Ordinal);
			},
			PanelElement.Stacked([TypingOnPagesTests.Text("one"), new PageBreakElement(), TypingOnPagesTests.Text("two"), new PageBreakElement(), TypingOnPagesTests.Text("three")]),
			TypingOnPagesTests.Text("Header"));
	}

	[Fact]
	public async Task GivenATextOverTwoPagesWhenDoubleClickedOnTheSecondThenTheCaretIsInTheWordsClicked()
	{
		await this.InWindow(
			async shown =>
			{
				// Act: at the start of the first line on the second page
				await shown.DoubleClickOnAsync(1, TypingOnPagesTests.Content.Child(0));

				// Assert: at a line's start, about as far down as the first page goes
				string text = shown.Box!.Text!;
				int line = text[..shown.Box.CaretIndex].Count(letter => letter == '\n') + 1;
				ElementBox[] parts = shown.Designer.ViewModel.Canvas.Pages.Select(page => page.Boxes.First(box => box.Path.Equals(TypingOnPagesTests.Content.Child(0)))).ToArray();
				Assert.Equal(2, parts.Length);
				Assert.Equal(1, shown.Designer.ViewModel.Canvas.TypingBox()?.Page);
				Assert.Equal((90 * parts[0].Height / (parts[0].Height + parts[1].Height)) + 1, line, 1.5);
			},
			PanelElement.Stacked([TypingOnPagesTests.Text(string.Join('\n', Enumerable.Range(1, 90).Select(number => "Line " + number)))]));
	}

	[Fact]
	public async Task GivenADoubleClickInterruptedWhenAnotherTextIsRightClickedThenNothingIsOpened()
	{
		await this.InWindow(async shown =>
		{
			// Arrange: the pointer is taken away before the second press is let go, as by another window
			Rect first = shown.Place(0);
			Rect second = shown.Place(1);
			Point on = shown.ToWindow(new Point(first.X + 6, first.Center.Y));
			Point other = shown.ToWindow(new Point(second.X + 6, second.Center.Y));
			IPointer? pointer = null;
			shown.Pages.AddHandler(InputElement.PointerPressedEvent, (sender, e) => pointer = e.Pointer, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
			shown.Window.MouseDown(on, MouseButton.Left);
			shown.Window.MouseUp(on, MouseButton.Left);
			shown.Window.MouseDown(on, MouseButton.Left);
			pointer!.Capture(null);
			Dispatcher.UIThread.RunJobs();

			// Act
			shown.Window.MouseDown(other, MouseButton.Right);
			shown.Window.MouseUp(other, MouseButton.Right);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Null(shown.Designer.ViewModel.Typing);
			Assert.Equal(TypingOnPagesTests.Content.Child(1), shown.Designer.ViewModel.ChosenElements.Single());
		});
	}

	private async Task InWindow(Func<Shown, Task> test, DocumentElement? content = null, DocumentElement? header = null)
	{
		await headless.Session.Dispatch(
			async () =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 800 };
				window.Show();

				designer.ViewModel.Open(new DesignDocument
				{
					Page    = PageSettings.For(MediaSize.A4),
					Header  = header,
					Content = content ?? PanelElement.Stacked([TypingOnPagesTests.Text("first text"), TypingOnPagesTests.Text("second text")]) with { Spacing = Length.FromMillimeters(40) }
				});

				Shown shown = new Shown(window, designer);
				await Shown.UntilAsync(() => designer.ViewModel.Canvas.Pages.Count > 0).ConfigureAwait(true);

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

	private static TextElement Text(string text)
	{
		return new TextElement { Runs = [new PlainTextRun { Text = text }] };
	}

	/// <summary>
	/// A designer in a window, with a text typed in on its pages.
	/// </summary>
	private sealed class Shown(Window window, DocumentDesigner designer)
	{
		public Window Window { get; } = window;

		public DocumentDesigner Designer { get; } = designer;

		public PageCanvas Pages { get; } = designer.GetVisualDescendants().OfType<PageCanvas>().Single();

		public TypingBox? Box
		{
			get
			{
				return this.Designer.TypingOver.Box;
			}
		}

		public Rect Place(int index)
		{
			CanvasViewModel canvas = this.Designer.ViewModel.Canvas;
			Rect page = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Pages.Bounds.Width)[0];
			double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;
			ElementBox box = canvas.Pages[0].Boxes.First(found => found.Path.Equals(TypingOnPagesTests.Content.Child(index)));

			return new Rect(page.X + (box.X * scale), page.Y + (box.Y * scale), box.Width * scale, box.Height * scale);
		}

		public double PageTop(int page)
		{
			CanvasViewModel canvas = this.Designer.ViewModel.Canvas;

			return PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Pages.Bounds.Width)[page].Y;
		}

		public async Task DoubleClickOnAsync(int page, ElementPath path)
		{
			CanvasViewModel canvas = this.Designer.ViewModel.Canvas;
			Rect sheet = PageCanvas.PlacePages(canvas.Pages, canvas.Zoom, this.Pages.Bounds.Width)[page];
			double scale = canvas.Zoom * CanvasViewModel.PixelsPerPoint;
			ElementBox box = canvas.Pages[page].Boxes.First(found => found.Path.Equals(path));
			Point point = new Point(sheet.X + (box.X * scale) + 1, sheet.Y + (box.Y * scale) + 4);

			// In sight, as a click is
			this.Pages.FindAncestorOfType<ScrollViewer>()!.Offset = new Vector(0, point.Y - 60);
			Dispatcher.UIThread.RunJobs();
			this.PressAt(point);
			this.PressAt(point);
			await this.SettleAsync().ConfigureAwait(true);
		}

		public TextRun[] Runs(int index)
		{
			return ((TextElement)this.Designer.ViewModel.Document.Get(TypingOnPagesTests.Content.Child(index))).Runs.ToArray();
		}

		public string Read(int index)
		{
			return TextRuns.Format(this.Runs(index));
		}

		public T InBar<T>(string name)
			where T : Control
		{
			return this.Designer.TypingOver.Bar!.GetVisualDescendants().OfType<T>().First(control => AutomationProperties.GetName(control)?.StartsWith(name, StringComparison.Ordinal) == true);
		}

		public static async Task UntilAsync(Func<bool> done)
		{
			for (int tries = 0; tries < 250 && !done(); tries++)
			{
				Dispatcher.UIThread.RunJobs();
				await Task.Delay(20).ConfigureAwait(true);
			}

			Dispatcher.UIThread.RunJobs();
			Assert.True(done());
		}

		public Point ToWindow(Point point)
		{
			return this.Pages.TranslatePoint(point, this.Window)!.Value;
		}

		public async Task ClickAsync(Point point)
		{
			this.PressAt(point);
			await this.SettleAsync().ConfigureAwait(true);
		}

		public async Task DoubleClickAsync(int index, double across)
		{
			Rect place = this.Place(index);
			Point point = new Point(place.X + across, place.Center.Y);
			this.PressAt(point);
			this.PressAt(point);
			await this.SettleAsync().ConfigureAwait(true);
		}

		public async Task PressAsync(Key key, PhysicalKey physical, RawInputModifiers keys)
		{
			this.Window.KeyPress(key, keys, physical, null);
			this.Window.KeyRelease(key, keys, physical, null);
			await this.SettleAsync().ConfigureAwait(true);
		}

		private void PressAt(Point point)
		{
			Point at = this.ToWindow(point);
			this.Window.MouseDown(at, MouseButton.Left);
			this.Window.MouseUp(at, MouseButton.Left);
			Dispatcher.UIThread.RunJobs();
		}

		private async Task SettleAsync()
		{
			Dispatcher.UIThread.RunJobs();

			// Shown for the text being typed in, or for none
			await Shown.UntilAsync(() => this.Designer.ViewModel.Typing is null ? this.Box is null : this.Box is { Opacity: 1 }).ConfigureAwait(true);
		}
	}
}
