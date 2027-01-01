using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <content>
/// The page tools in the window (ADR 0103).
/// </content>
public sealed partial class ScanDialogTests
{
	/// <summary>Makes adjusted pages again.</summary>
	private readonly FakePageMaker maker = new FakePageMaker();

	[Fact]
	public async Task GivenTheKeyboardWhenAPageIsCroppedThenItStaysWhereTheUserNeedsIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);
			ScanDialogModel model = Model(window);
			Find<Button>(window, "AdjustButton").Focus();
			List<(bool, bool)> shown = [describe()];

			// Act — open the tools, type a number, go up one, and apply it to every page
			await PressAsync(window, PhysicalKey.Enter);
			await WaitAsync(() => FindField(window, "CropLeftBox").IsFocused);
			FindField(window, "CropLeftBox").SelectAll();
			window.KeyTextInput("12.5");
			await PressAsync(window, PhysicalKey.Tab);
			await PressAsync(window, PhysicalKey.ArrowUp);
			decimal? top = model.Adjuster?.Top;
			shown.Add(describe());
			Find<CheckBox>(window, "EveryPageBox").Focus();
			await PressAsync(window, PhysicalKey.Space);
			Find<Button>(window, "ApplyButton").Focus();
			await PressAsync(window, PhysicalKey.Enter);
			await WaitAsync(() => Find<Button>(window, "AdjustButton").IsFocused);

			shown.Add(describe());

			// Assert — meanwhile no other page can be chosen, and all of this one is shown
			Assert.Equal([(true, false), (false, true), (true, false)], shown);
			Assert.Equal(1, top);
			Assert.All(model.Pages.Items, page => Assert.Equal(new PageCrop(12.5, 1, 0, 0), page.SeenCrop));
			Assert.Equal(["Page 1 of 2, adjusted", "Pages adjusted: 2"], ListSaid(window));
			Assert.Equal("Page 1 of 2, adjusted", NameOf(Find<ListBox>(window, "PagesBox").ContainerFromIndex(0)!)); // It is shown
			window.Close();

			(bool, bool) describe()
			{
				return (Find<ListBox>(window, "PagesBox").IsEffectivelyEnabled, Find<PagePicture>(window, "LargePage").IsWhole);
			}
		});
	}

	[Fact]
	public async Task GivenTheKeyboardWhenAPageIsStraightenedAndBrightenedThenThePictureFollowsAndLinesComeAndGo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			await OpenToolsAsync(window);
			PagePicture picture = Find<PagePicture>(window, "LargePage");
			CropFrame frame = Find<CropFrame>(window, "CropFrame");
			List<bool> lines = [frame.HasLines];
			FindField(window, "CropBottomBox").Focus();

			// Act — on from the last side, past no slider
			await PressAsync(window, PhysicalKey.Tab);
			bool isAtAngle = FindField(window, "AngleTool").IsFocused;
			lines.Add(frame.HasLines);
			await PressAsync(window, PhysicalKey.ArrowUp);
			await PressAsync(window, PhysicalKey.ArrowUp);
			await PressAsync(window, PhysicalKey.Tab);
			lines.Add(frame.HasLines);
			await PressAsync(window, PhysicalKey.ArrowDown);
			await PressAsync(window, PhysicalKey.Tab);
			FindField(window, "ContrastTool").SelectAll();
			window.KeyTextInput("12.4");
			await PressAsync(window, PhysicalKey.Tab);
			PageAdjustments? shown = picture.Preview;
			Find<Button>(window, "ApplyButton").Focus();
			await PressAsync(window, PhysicalKey.Enter);

			// Assert
			PageAdjustments expected = new PageAdjustments { Angle = 0.2, Brightness = -5, Contrast = 12 };
			Assert.True(isAtAngle);
			Assert.Equal([false, true, false], lines);
			Assert.Equal(expected, shown);
			Assert.Null(picture.Preview);
			Assert.Equal(expected, Model(window).Pages.Items[0].Adjustments);
			window.Close();
		});
	}

	[Theory]
	[InlineData("CropTopBox", "20", PhysicalKey.ArrowUp, 21)]
	[InlineData("CropTopBox", "20", PhysicalKey.ArrowDown, 19)]
	[InlineData("AngleTool", "-2", PhysicalKey.ArrowUp, -1.9)]
	[InlineData("AngleTool", "-2", PhysicalKey.ArrowDown, -2.1)]
	[InlineData("ContrastTool", "99", PhysicalKey.ArrowUp, 100)]
	public async Task GivenANumberTypedWhenAnArrowKeyIsPressedThenTheFirstPressChangesIt(string name, string typed, PhysicalKey key, double expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			await OpenToolsAsync(window);
			TextBox field = FindField(window, name);

			// Act — with all of it chosen, and with the cursor in the middle
			List<double?> values = [];

			foreach (int caret in new[] { -1, 1 })
			{
				field.Focus();
				field.SelectAll();
				window.KeyTextInput(typed);

				if (caret < 0)
				{
					field.SelectAll();
				}
				else
				{
					field.CaretIndex = caret;
				}

				await PressAsync(window, key);
				values.Add((double?)Find<Control>(window, name).GetSelfAndVisualDescendants().OfType<NumericUpDown>().Single().Value);
			}

			// Assert
			Assert.Equal([expected, expected], values);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenASliderWhenMovedThenItsFieldFollowsAndTheOtherWayRound()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			await OpenToolsAsync(window);
			TextBox field = FindField(window, "AngleTool");
			Slider slider = Find<ContentControl>(window, "AngleTool").GetVisualDescendants().OfType<Slider>().Single();

			// Act
			slider.Value = -2.34;
			string? dragged = field.Text;
			Model(window).Adjuster!.Angle.Typed = 4; // It is open

			// Assert
			Assert.Equal((-2.3).ToString(CultureInfo.CurrentCulture), dragged);
			Assert.Equal(4, slider.Value);
			window.Close();
		});
	}

	[Theory]
	[InlineData("nl-NL", "12.5", "12,5")]
	[InlineData("nl-NL", "12,5", "12,5")]
	[InlineData("en-GB", "12,5", "12.5")]
	[InlineData("en-GB", "12.5", "12.5")]
	[InlineData("en-GB", "twelve", "3")]
	[InlineData("fa-IR", "12\u066B5", "12\u066B5")]
	public async Task GivenANumberTypedWithEitherSeparatorWhenLeftThenItIsUnderstood(string culture, string typed, string expected)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentCulture;

			try
			{
				// Arrange
				CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
				ScanDialogWindow window = await this.ShowWithPagesAsync(1);
				await OpenToolsAsync(window);
				Model(window).Adjuster!.Left = 3; // It is open
				TextBox field = FindField(window, "CropLeftBox");

				// Act
				field.SelectAll();
				window.KeyTextInput(typed);
				await PressAsync(window, PhysicalKey.Tab);

				// Assert
				Assert.Equal(expected, field.Text);
				Assert.Equal(expected, Model(window).Adjuster?.Left?.ToString(CultureInfo.CurrentCulture));
				window.Close();
			}
			finally
			{
				CultureInfo.CurrentCulture = before;
			}
		});
	}

	[Fact]
	public async Task GivenTheToolsWhenEscapeIsPressedThenOnlyTheyGo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			ScanDialogModel model = Model(window);
			await OpenToolsAsync(window);
			model.Adjuster!.Left = 9; // It is open

			// Act — held, which mustn't cancel the dialog as well
			await HoldAsync(window, PhysicalKey.Escape);
			await WaitAsync(() => Find<Button>(window, "AdjustButton").IsFocused);

			// Assert
			Assert.Equal((false, false, false), (model.IsAdjusting, model.IsAskingToDiscard, model.Pages.Items[0].IsAdjusted));
			Assert.True(window.IsVisible);
			Assert.True(Find<Button>(window, "ScanButton").IsEffectivelyVisible);
			window.Close();
		});
	}

	[Theory]
	[InlineData(0, 0.5, 0.25, 0.1, "17 0 0 0")]
	[InlineData(1, 0.5, -0.25, 0.1, "0 0 17 0")]
	[InlineData(0.5, 1, 0.1, -0.5, "0 0 0 42.3")]
	[InlineData(0, 0, 0.5, 0.5, "34 42.3 0 0")]
	[InlineData(1, 1, -2, -2, "0 0 63 79.6")]
	[InlineData(0.5, 0.5, 0.2, 0.2, "0 0 0 0")]
	public async Task GivenTheFrameWhenDraggedThenItsEdgeGoesAlong(double fromX, double fromY, double byX, double byY, string expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a page of 67.7 by 84.7 mm, taken hold of a little inside its edge
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			await OpenToolsAsync(window);
			Rect page = FindPage(window);
			Point start = page.TopLeft + new Point(page.Width * fromX, page.Height * fromY) + new Point(3 * (1 - (2 * fromX)), 3 * (1 - (2 * fromY)));
			Point end = start + new Point(page.Width * byX, page.Height * byY);

			// Act
			window.MouseDown(start, MouseButton.Left);
			window.MouseMove(end, RawInputModifiers.LeftMouseButton);
			window.MouseUp(end, MouseButton.Left);
			window.MouseMove(start);

			// Assert — left, top, right and bottom, as the fields have it too
			PageCrop crop = Model(window).Adjuster!.Crop; // It is open
			Assert.Equal(expected, FormattableString.Invariant($"{Math.Round(crop.Left)} {Math.Round(crop.Top, 1)} {Math.Round(crop.Right)} {Math.Round(crop.Bottom, 1)}"));
			Assert.Equal(crop.Left, (double?)Find<NumericUpDown>(window, "CropLeftBox").Value);
			Assert.Equal(crop.Bottom, (double?)Find<NumericUpDown>(window, "CropBottomBox").Value);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAnEdgeBeingDraggedWhenEscapeIsPressedThenItGoesBackAndTheToolsStay()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			await OpenToolsAsync(window);
			ScanDialogModel model = Model(window);
			model.Adjuster!.Top = 6; // It is open
			Rect page = FindPage(window);

			// Act
			window.MouseDown(new Point(page.Left, page.Center.Y), MouseButton.Left);
			window.MouseMove(page.Center, RawInputModifiers.LeftMouseButton);
			double meanwhile = model.Adjuster.Crop.Left;
			await PressAsync(window, PhysicalKey.Escape);
			window.MouseMove(new Point(page.Right, page.Center.Y), RawInputModifiers.LeftMouseButton);
			window.MouseUp(page.Center, MouseButton.Left);

			// Assert
			Assert.InRange(meanwhile, 33, 35);
			Assert.Equal(new PageCrop(0, 6, 0, 0), model.Adjuster?.Crop);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenANegativeNumberWhenOneDigitOfItIsTypedOverThenItIsUnderstoodInEveryCulture()
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentCulture;

			try
			{
				List<decimal?> angles = new List<decimal?>();

				foreach (string culture in new[] { "fa-IR", "ar-EG", "he-IL", "sv-SE", "en-GB" })
				{
					// Arrange — the field writes the minus sign as the culture does
					CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
					ScanDialogWindow window = await this.ShowWithPagesAsync(1);
					await OpenToolsAsync(window);
					AdjusterValue angle = Model(window).Adjuster!.Angle; // It is open
					angle.Typed = -2.5m;
					TextBox field = FindField(window, "AngleTool");

					// Act — the last digit
					field.Focus();
					field.SelectionStart = field.Text!.Length - 1; // It shows the number
					field.SelectionEnd = field.Text.Length;
					window.KeyTextInput("7");
					await PressAsync(window, PhysicalKey.Tab);
					angles.Add(angle.Typed);
					window.Close();
				}

				// Assert
				Assert.Equal([-2.7m, -2.7m, -2.7m, -2.7m, -2.7m], angles);
			}
			finally
			{
				CultureInfo.CurrentCulture = before;
			}
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAnEdgeHeldWithAFingerWhenAnotherTouchesTheFrameThenOnlyTheFirstMovesIt(bool isOtherOnSameCorner)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			await OpenToolsAsync(window);
			PageAdjuster adjuster = Model(window).Adjuster!; // It is open
			CropFrame frame = Find<CropFrame>(window, "CropFrame");
			Rect page = FindPage(window);
			Point inside = new Point(page.Width / 4, page.Height / 4);

			// Act — the second comes, moves and goes while the first holds the top left corner
			IHeadlessTouchPointer first = window.TouchBegin(page.TopLeft);
			window.TouchMove(first, page.TopLeft + inside);
			PageCrop held = adjuster.Crop;
			Point other = isOtherOnSameCorner ? page.TopLeft + inside : page.BottomRight;
			IHeadlessTouchPointer second = window.TouchBegin(other);
			window.TouchMove(second, page.Center);
			PageCrop meanwhile = adjuster.Crop;
			window.TouchEnd(second, page.Center);
			(PageCrop, bool) after = (adjuster.Crop, frame.IsDragging);
			window.TouchMove(first, page.Center);
			PageCrop movedOn = adjuster.Crop;
			window.TouchEnd(first, page.Center);

			// Assert — of 67.7 by 84.7 mm
			Assert.Equal((17, 21), (Math.Round(held.Left), Math.Round(held.Top)));
			Assert.Equal(held, meanwhile);
			Assert.Equal((held, true), after);
			Assert.Equal((34, 42), (Math.Round(movedOn.Left), Math.Round(movedOn.Top)));
			Assert.Equal((movedOn, false), (adjuster.Crop, frame.IsDragging));
			window.Close();
		});
	}

	[Fact]
	public async Task GivenTheToolsWhenReadByAScreenReaderThenEachFieldSaysItsSideAndUnit()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);

			// Act
			await OpenToolsAsync(window);

			// Assert — the keyboard is in the text box within
			string[] names = ["CropLeftBox", "CropTopBox", "CropRightBox", "CropBottomBox", "AngleTool", "BrightnessTool", "ContrastTool"];

			Assert.Equal
			(
				[
					"Off the left, in millimetres",
					"Off the top, in millimetres",
					"Off the right, in millimetres",
					"Off the bottom, in millimetres",
					"Straighten, in degrees clockwise",
					"Brightness, from -100 to 100",
					"Contrast, from -100 to 100"
				],
				names.Select(name => NameOf(FindField(window, name)))
			);

			Assert.All(["EveryPageBox", "AsScannedButton", "ApplyButton", "LeaveButton"], name => Assert.NotEmpty(NameOf(Find<Control>(window, name))));
			window.Close();
		});
	}

	[Theory]
	[InlineData("en")]
	[InlineData("nl")]
	public async Task GivenASmallScreenWhenAPageIsAdjustedThenTheButtonsAreInSightAndTheToolsScroll(string language)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange — as small as the window goes
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
				ScanDialogWindow window = await this.ShowWithPagesAsync(2, new Size(780, 340));

				// Act
				await OpenToolsAsync(window);

				// Assert
				Assert.All(["AsScannedButton", "ApplyButton", "LeaveButton"], name =>
				{
					Button button = Find<Button>(window, name);
					Assert.InRange(button.TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y, 1, window.ClientSize.Height); // It is in the window
					Assert.InRange(button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X, 1, window.ClientSize.Width);
				});

				Assert.True(Find<ScrollViewer>(window, "ToolsBox").ScrollBarMaximum.Y > 0);
				window.Close();
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
	}

	[Theory]
	[InlineData("en")]
	[InlineData("nl")]
	public async Task GivenAnOrdinaryScreenWhenAPageIsAdjustedThenEveryToolIsInSight(string language)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
				ScanDialogWindow window = await this.ShowWithPagesAsync(2);

				// Act
				await OpenToolsAsync(window);

				// Assert — also that straightening isn't for every page
				Assert.Equal(0, Find<ScrollViewer>(window, "ToolsBox").ScrollBarMaximum.Y);
				window.Close();
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAdjustedPagesWhenDoneIsHeldThenTheyAreMadeAndStopHasTheKeyboardUntilItIsStopped(bool isReleasedForEachRepeat)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			ScanDialogModel model = Model(window);
			Assert.True(model.Pages.Items[0].TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 0, 0, 0) }));
			TaskCompletionSource<byte[]> making = new TaskCompletionSource<byte[]>();
			this.maker.Make = (_, token) => making.Task.WaitAsync(token);
			Find<Button>(window, "DoneButton").Focus();

			// Act — holding the key mustn't stop it again
			await HoldAsync(window, PhysicalKey.Enter, isReleasedForEachRepeat);
			await WaitAsync(() => Find<Button>(window, "CancelButton").IsFocused);
			(bool, bool) held = (model.IsPreparing, model.IsCancelling);
			string[] said = ListSaid(window);
			window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await PressAsync(window, PhysicalKey.Escape);
			await WaitAsync(() => Find<Button>(window, "DoneButton").IsFocused);

			// Assert
			Assert.Equal((true, false), held);
			Assert.Contains("Preparing page 1 of 1…", said);
			Assert.Equal((false, false, null), (model.IsPreparing, model.IsAskingToDiscard, model.Result));

			// Act — and the next time it is done
			making.SetResult([7]);
			await Task.Delay(80, TestContext.Current.CancellationToken); // Or it still counts as held
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await WaitAsync(() => !window.IsVisible);

			// Assert
			Assert.Equal(1, model.Result?.Count);
			model.Result?.Dispose();
		});
	}

	[Fact]
	public async Task GivenAdjustedPagesWhenOneCannotBeMadeThenTheKeyboardGoesBackToDone()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			Assert.True(Model(window).Pages.Items[0].TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 0, 0, 0) }));
			TaskCompletionSource<byte[]> making = new TaskCompletionSource<byte[]>();
			this.maker.Make = (_, _) => making.Task;
			Find<Button>(window, "DoneButton").Focus();
			await PressAsync(window, PhysicalKey.Enter);
			await WaitAsync(() => Find<Button>(window, "CancelButton").IsFocused);

			// Act
			making.SetException(new ScanException("Damaged"));
			await WaitAsync(() => !Model(window).IsPreparing);
			await Task.Delay(50, TestContext.Current.CancellationToken);

			// Assert — not on Cancel, which could now lose the pages
			Assert.True(Find<Button>(window, "DoneButton").IsFocused);
			Assert.Contains("Page 1 can't be made as you adjusted it.", ListSaid(window));
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAPageTheDecoderRefusesWhenDoneThenTheAppsDialogStaysAndSaysWhich()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — as an app opens it, with Avalonia's own decoder, which has none here
			this.office.Scans.Enqueue(new OfficeScanJob { Pages = [FakePages.CreateJpeg(1, 800, 1000, 300, 300, true)] });
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));
			ScanDialogModel model = Model(window);
			await model.ScanCommand.ExecuteAsync(null);
			Assert.True(model.Pages.Items[0].TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 0, 0, 0) }));

			// Act
			await model.DoneCommand.ExecuteAsync(null);

			// Assert
			Assert.False(scanning.IsCompleted);
			Assert.Contains("Page 1 can't be made as you adjusted it.", ListSaid(window));
			owner.Close();
		});
	}

	/// <summary>Finds the text box in a field for a number, which has the keyboard.</summary>
	private static TextBox FindField(ScanDialogWindow window, string name)
	{
		window.UpdateLayout(); // It has no text box before

		return Find<Control>(window, name).GetVisualDescendants().OfType<TextBox>().Single();
	}

	/// <summary>Finds where the whole page is shown, in the window.</summary>
	private static Rect FindPage(ScanDialogWindow window)
	{
		PagePicture picture = Find<PagePicture>(window, "LargePage");
		Rect page = picture.FindWhole();

		return new Rect(picture.TranslatePoint(page.TopLeft, window) ?? default, page.Size);
	}

	/// <summary>Opens the tools for the page chosen, and waits until the keyboard is there.</summary>
	private static async Task OpenToolsAsync(ScanDialogWindow window)
	{
		Model(window).AdjustCommand.Execute(null);
		await WaitAsync(() => FindField(window, "CropLeftBox").IsFocused);
		window.UpdateLayout();
	}

	/// <summary>Shows the window without an app, so the pages are made by <see cref="maker"/>, and scans pages of 67.7 by
	/// 84.7 mm.</summary>
	private async Task<ScanDialogWindow> ShowWithPagesAsync(int count, Size? screen = null)
	{
		this.office.Scans.Enqueue(new OfficeScanJob
		{
			Pages = [.. Enumerable.Range(1, count).Select(number => FakePages.CreateJpeg(number, 800, 1000, 300, 300, true))]
		});

		ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
		{
			Catalog = new OfficeScannerCatalog(this.office),
			Maker   = this.maker,
			Memory  = new ScanDialogMemory()
		});

		ScanDialogWindow window = new ScanDialogWindow(model);
		window.LimitTo(screen ?? new Size(1920, 1040));
		window.Show();
		await WaitAsync(() => model.ScanCommand.CanExecute(null));
		await model.ScanCommand.ExecuteAsync(null);
		await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
		window.UpdateLayout();

		return window;
	}
}
