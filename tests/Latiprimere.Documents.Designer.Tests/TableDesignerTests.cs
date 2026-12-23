using System.Text;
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
using Latiprimere.Documents.Designer.Tests.Models;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// A table's commands from a cell's menu and the keyboard, and a table made from a list with its check boxes (ADR 0081,
/// VD-7h and VD-8 step 4), in Avalonia's headless platform.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class TableDesignerTests(HeadlessSessionFixture headless)
{
	/// <summary>The sample's table.</summary>
	private static readonly ElementPath Table = ElementPath.Root(DesignPart.Content).Child(3);

	[Fact]
	public async Task GivenACellsTextWhenAColumnIsInsertedFromTheMenuOrByKeyThenItGoesBesideIt()
	{
		// Act
		(int fromMenu, int byKey, int afterDelete) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = await TableDesignerTests.Show();
				designer.ViewModel.Choose(TableDesignerTests.Table.Child(3));
				MenuItem table = designer.ElementMenuForTests.Items.OfType<MenuItem>().Single(item => Equals(item.Header, DesignerStrings.ToolTable));
				MenuItem left = table.Items.OfType<MenuItem>().Single(item => Equals(item.Header, DesignerStrings.TableInsertColumnLeft));
				left.Command!.Execute(left.CommandParameter);
				int menu = TableDesignerTests.Columns(designer);

				designer.GetVisualDescendants().OfType<PageCanvas>().Single().Focus();
				window.KeyPress(Key.Right, RawInputModifiers.Alt | RawInputModifiers.Shift, PhysicalKey.ArrowRight, null);
				int key = TableDesignerTests.Columns(designer);
				window.KeyPress(Key.Back, RawInputModifiers.Alt | RawInputModifiers.Shift, PhysicalKey.Backspace, null);
				int deleted = TableDesignerTests.Columns(designer);
				window.Close();

				return (menu, key, deleted);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal((3, 4, 3), (fromMenu, byKey, afterDelete));
	}

	[Fact]
	public async Task GivenAListInTheModelPanelWhenATableIsMadeOfItThenItsValuesAreCheckBoxesAndItIsPlaced()
	{
		// Act
		(string?[] names, bool focused, string? repeat, bool closed) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = await TableDesignerTests.Show();
				using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(ModelSamples.Order));
				designer.OpenModelDescription(stream, "shop.lpdm");
				ModelPanelViewModel panel = designer.ViewModel.ModelPanel;
				panel.SelectedField = panel.Fields.Single(field => field.Name == "Lines");
				Dispatcher.UIThread.RunJobs();

				Button button = designer.FindControl<Button>("MakeTableButton")!;
				Assert.True(button.IsVisible);
				button.Command!.Execute(null);
				Dispatcher.UIThread.RunJobs();

				Flyout flyout = (Flyout)Avalonia.Controls.Primitives.FlyoutBase.GetAttachedFlyout(designer.FindControl<Control>("Pages")!)!;
				Control content = (Control)flyout.Content!;
				CheckBox[] boxes = content.GetVisualDescendants().OfType<CheckBox>().ToArray();
				string?[] found = boxes.Select(AutomationProperties.GetName).ToArray();
				bool first = boxes.Length > 0 && boxes[0].IsFocused;
				Button make = content.GetVisualDescendants().OfType<Button>().Single(each => Equals(each.Content, DesignerStrings.MakeTableMake));
				make.Command!.Execute(null);
				Dispatcher.UIThread.RunJobs();
				string? repeats = (designer.ViewModel.Document.Get(ElementPath.Root(DesignPart.Content).Child(4)) as TableElement)?.Rows[0].Repeat;
				bool isClosed = !flyout.IsOpen;
				window.Close();

				return (found, first, repeats, isClosed);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["Description", "Quantity"], names);
		Assert.True(focused);
		Assert.Equal("Lines", repeat);
		Assert.True(closed);
	}

	/// <summary>Counts the sample table's columns.</summary>
	/// <param name="designer">The designer.</param>
	/// <returns>How many.</returns>
	private static int Columns(DocumentDesigner designer)
	{
		return ((TableElement)designer.ViewModel.Document.Get(TableDesignerTests.Table)).Columns.Count;
	}

	/// <summary>Shows the designer with the sample open, its pages drawn.</summary>
	/// <returns>The window and the designer.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer)> Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(SampleDocuments.Containers());

		for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
		{
			Dispatcher.UIThread.RunJobs();
			await Task.Delay(20).ConfigureAwait(true);
		}

		return (window, designer);
	}
}
