using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// The designer's toolbar (ADR 0081, VD-8 step 3): its commands as icons, F6 to it and back, the arrow keys across it,
/// Design and Filled, and the table's commands while a table is chosen; in Avalonia's headless platform.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class DesignerToolbarTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public async Task GivenTheDesignerWhenShownThenEveryToolbarButtonHasANameAndATooltip()
	{
		// Act
		(string?[] names, bool tips) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer, Panel toolbar) = DesignerToolbarTests.Show();
				Button[] buttons = toolbar.GetVisualDescendants().OfType<Button>().ToArray();
				(string?[], bool) result = (
					buttons.Select(button => AutomationProperties.GetName(button) ?? button.Content as string).ToArray(),
					buttons.All(button => ToolTip.GetTip(button) is string));
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(
			[
				DesignerStrings.ToolUndo, DesignerStrings.ToolRedo,
				DesignerStrings.ToolCut, DesignerStrings.ToolCopy, DesignerStrings.ToolPaste, DesignerStrings.ToolDuplicate, DesignerStrings.ToolDelete,
				DesignerStrings.ToolMoveUp, DesignerStrings.ToolMoveDown,
				DesignerStrings.ToolParts, DesignerStrings.ViewDesign, DesignerStrings.ViewFilled, DesignerStrings.ToolTable,
				DesignerStrings.ArrangeLeft, DesignerStrings.ArrangeCentre, DesignerStrings.ArrangeRight, DesignerStrings.ArrangeTop, DesignerStrings.ArrangeMiddle, DesignerStrings.ArrangeBottom,
				DesignerStrings.ArrangeSpaceAcross, DesignerStrings.ArrangeSpaceDown, DesignerStrings.ArrangeSameWidth, DesignerStrings.ArrangeSameHeight
			],
			names);
		Assert.True(tips);
	}

	[Fact]
	public async Task GivenAPropertysBoxFocusedWhenF6AndTheArrowsArePressedThenTheToolbarIsCrossedAndF6GoesBack()
	{
		// Act
		(string? first, string? right, string? end, string? round, string? again, bool back) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer, _) = DesignerToolbarTests.Show();
				designer.ViewModel.Choose(DesignerToolbarTests.Content.Child(1));
				Dispatcher.UIThread.RunJobs();
				TextBox box = designer.GetVisualDescendants().OfType<TextBox>().Last(found => found.IsEffectivelyVisible && found.IsEffectivelyEnabled);
				box.Focus();

				string? start = DesignerToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				string? next = DesignerToolbarTests.Press(window, Key.Right, PhysicalKey.ArrowRight);
				string? last = DesignerToolbarTests.Press(window, Key.End, PhysicalKey.End);
				string? over = DesignerToolbarTests.Press(window, Key.Right, PhysicalKey.ArrowRight);
				DesignerToolbarTests.Press(window, Key.Right, PhysicalKey.ArrowRight);
				DesignerToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				bool returned = box.IsFocused;
				string? remembered = DesignerToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				DesignerToolbarTests.Press(window, Key.Escape, PhysicalKey.Escape);
				(string?, string?, string?, string?, string?, bool) result = (start, next, last, over, remembered, returned && box.IsFocused);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert: nothing's been done, so Undo and Redo are passed over, and so is Paste
		Assert.Equal(DesignerStrings.ToolCut, first);
		Assert.Equal(DesignerStrings.ToolCopy, right);
		Assert.Equal(DesignerStrings.ArrangeBottom, end);
		Assert.Equal(DesignerStrings.ToolCut, round);
		Assert.Equal(DesignerStrings.ToolCopy, again);
		Assert.True(back);
	}

	[Fact]
	public async Task GivenTheLastEditUndoneFromTheToolbarWhenUndoCantBeUsedThenTheFocusStaysInTheToolbar()
	{
		// Act
		(string? first, string? after) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer, _) = DesignerToolbarTests.Show();
				designer.ViewModel.Choose(DesignerToolbarTests.Content.Child(1));
				designer.ViewModel.DuplicateCommand.Execute(null);
				Dispatcher.UIThread.RunJobs();
				designer.GetVisualDescendants().OfType<PageCanvas>().Single().Focus();
				string? undo = DesignerToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				string? next = DesignerToolbarTests.Press(window, Key.Space, PhysicalKey.Space);
				window.Close();

				return Task.FromResult((undo, next));
			},
			TestContext.Current.CancellationToken);

		// Assert: on to Redo, which can now be used
		Assert.Equal(DesignerStrings.ToolUndo, first);
		Assert.Equal(DesignerStrings.ToolRedo, after);
	}

	[Fact]
	public async Task GivenTheToolbarWhenFilledIsPressedOrATableChosenThenItShowsIt()
	{
		// Act
		(bool filled, bool design, bool designAgain, bool before, bool inTable) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer, Panel toolbar) = DesignerToolbarTests.Show();
				RadioButton[] views = toolbar.GetVisualDescendants().OfType<RadioButton>().ToArray();
				Button table = toolbar.GetVisualDescendants().OfType<DropDownButton>().Last();
				views[1].IsChecked = true;
				bool isFilled = designer.IsFilled;
				bool isDesign = views[0].IsChecked == true;
				designer.IsFilled = false;
				Dispatcher.UIThread.RunJobs();
				bool goneBack = views[0].IsChecked == true && views[1].IsChecked == false;
				bool shown = table.IsEffectivelyVisible;
				designer.ViewModel.Choose(DesignerToolbarTests.Content.Child(3));
				Dispatcher.UIThread.RunJobs();
				(bool, bool, bool, bool, bool) result = (isFilled, isDesign, goneBack, shown, table.IsEffectivelyVisible);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(filled);
		Assert.False(design);
		Assert.True(designAgain);
		Assert.False(before);
		Assert.True(inTable);
	}

	[Fact]
	public async Task GivenPlacedItemsWhenChosenThenTheToolbarOffersToAlignAndSpaceThemAndDoes()
	{
		// Act
		(bool none, bool one, bool spacingOne, bool spacingTwo, double[] lefts) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer, Panel toolbar) = DesignerToolbarTests.Show();
				ElementPath panel = DesignerToolbarTests.Content.Child(2);
				designer.ViewModel.SelectedNode = designer.ViewModel.Outline[0];
				Dispatcher.UIThread.RunJobs();
				Button left = button(DesignerStrings.ArrangeLeft);
				Button width = button(DesignerStrings.ArrangeSameWidth);
				bool whenNone = left.IsEffectivelyVisible;
				designer.ViewModel.Choose(panel.Child(0));
				designer.ViewModel.DuplicateCommand.Execute(null);
				Dispatcher.UIThread.RunJobs();
				(bool shown, bool spacing) = (left.IsEffectivelyVisible && left.IsEffectivelyEnabled, width.IsEffectivelyVisible);
				designer.ViewModel.ChooseAll([panel.Child(0), panel.Child(1)], add: false);
				Dispatcher.UIThread.RunJobs();
				bool both = width.IsEffectivelyVisible && width.IsEffectivelyEnabled && !button(DesignerStrings.ArrangeSpaceAcross).IsEffectivelyEnabled;
				Point at = left.TranslatePoint(new Point(left.Bounds.Width / 2, left.Bounds.Height / 2), window)!.Value;
				window.MouseDown(at, MouseButton.Left);
				window.MouseUp(at, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				double[] places = ((PanelElement)designer.ViewModel.Document.Get(panel)).Items.Take(2).Select(item => item.X!.Value.Millimeters).ToArray();
				window.Close();

				return Task.FromResult((whenNone, shown, spacing, both, places));

				Button button(string name)
				{
					return toolbar.GetVisualDescendants().OfType<Button>().Single(found => AutomationProperties.GetName(found) == name);
				}
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal((false, true, false, true), (none, one, spacingOne, spacingTwo));
		Assert.Equal(lefts[0], lefts[1], 6);
	}

	/// <summary>
	/// Shows the sample in a window.
	/// </summary>
	/// <returns>The window, the designer and its toolbar.</returns>
	private static (Window Window, DocumentDesigner Designer, Panel Toolbar) Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(SampleDocuments.Containers());
		Dispatcher.UIThread.RunJobs();

		return (window, designer, designer.FindControl<Panel>("DesignerToolbar")!);
	}

	/// <summary>
	/// Presses a key and lets it go.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="key">The key.</param>
	/// <param name="physical">Where it is on the keyboard.</param>
	/// <returns>The name of the button that has the focus then, or <see langword="null"/>.</returns>
	private static string? Press(Window window, Key key, PhysicalKey physical)
	{
		window.KeyPress(key, RawInputModifiers.None, physical, null);
		window.KeyRelease(key, RawInputModifiers.None, physical, null);
		Dispatcher.UIThread.RunJobs();

		return window.FocusManager!.GetFocusedElement() is Button button ? AutomationProperties.GetName(button) ?? button.Content as string : null;
	}
}
