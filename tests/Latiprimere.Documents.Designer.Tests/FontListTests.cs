using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Fonts;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// The font lists in the properties panel, drawn headless (ADR 0089, D10): the computer's fonts listed, one whose
/// licence forbids embedding greyed with why, a font chosen embedded, and <b>Add font from file…</b> for a style's
/// font but not its fallback.
/// </summary>
/// <param name="headless">The headless session the designer is drawn in.</param>
public sealed class FontListTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenTheComputersFontsWhenTheListIsOpenedThenTheForbiddenOneIsGreyedAndAChosenOneIsEmbedded()
	{
		// Act
		(int count, bool forbiddenEnabled, object? tip, bool fallbackButton, bool fontButton, FontFamily chosen) = await headless.Session.Dispatch(
			async () =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 800 };
				window.Show();
				designer.ViewModel.Open(SampleDocuments.Containers());
				designer.ViewModel.Choose(ElementPath.Root(DesignPart.Content).Child(0));
				await designer.ViewModel.FindFontsAsync(() => Task.FromResult<IReadOnlyList<FoundFamily>>([TestFontFiles.NotoSans(), TestFontFiles.Forbidden()]));
				Dispatcher.UIThread.RunJobs();

				ComboBox font = FontListTests.List(designer, DesignerStrings.PropertyFont);
				font.IsDropDownOpen = true;
				Dispatcher.UIThread.RunJobs();
				ComboBoxItem forbidden = (ComboBoxItem)font.ContainerFromIndex(6)!;
				(bool, object?) greyed = (forbidden.IsEnabled, ToolTip.GetTip(forbidden));
				font.IsDropDownOpen = false;
				font.SelectedIndex = 5;
				Dispatcher.UIThread.RunJobs();

				bool button(string name)
				{
					return FontListTests.List(designer, name).FindAncestorOfType<StackPanel>()!.GetVisualDescendants().OfType<Button>().Any(found => found.IsVisible && Equals(found.Content, DesignerStrings.FontAddFromFile));
				}

				TextElement text = (TextElement)designer.ViewModel.Document.Get(ElementPath.Root(DesignPart.Content).Child(0));
				(int, bool, object?, bool, bool, FontFamily) result = (font.ItemCount, greyed.Item1, greyed.Item2, button(DesignerStrings.PropertyFallbackFont), button(DesignerStrings.PropertyFont), text.Runs[0].Style!.Family);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(7, count);
		Assert.False(forbiddenEnabled);
		Assert.Contains("restricted licence", tip as string, StringComparison.Ordinal);
		Assert.False(fallbackButton);
		Assert.True(fontButton);
		Assert.Equal(TestFontFiles.NotoSans().Load(), chosen);
	}

	/// <summary>
	/// Finds a property's list by its name.
	/// </summary>
	private static ComboBox List(DocumentDesigner designer, string name)
	{
		return designer.GetVisualDescendants().OfType<ComboBox>().Single(box => AutomationProperties.GetName(box) == name);
	}
}
