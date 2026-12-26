using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Designer.Dialogs;
using Latiprimere.Designer.Starters;
using Latiprimere.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer;
using Xunit;

namespace Latiprimere.Designer.Tests;

/// <summary>
/// What a new document starts from (ADR 0081, VD-8 step 5): each example opened filled, for its model and unchanged,
/// what's asked and in what order, and the window that offers them.
/// </summary>
/// <param name="headless">The headless session, one for all the tests, as Avalonia has one UI thread.</param>
[Collection(HeadlessSession.Name)]
public sealed class StarterTests(HeadlessSession headless)
{
	[Theory]
	[InlineData(1, "invoice.lpdm")]
	[InlineData(2, "packing-slip.lpdm")]
	[InlineData(3, "shipping-label.lpdm")]
	public async Task GivenAnExampleWhenStartedFromThenItIsFilledOnOnePageWithNothingToSaveOrFix(int index, string model)
	{
		// Act
		(bool filled, bool modified, int pages, string[] texts) = await headless.Session.Dispatch(
			() =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 900 };
				window.Show();
				Starter.All[index].OpenIn(new DesignerSurface(designer));
				Dispatcher.UIThread.RunJobs();
				string[] shown = window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text ?? string.Empty).ToArray();
				(bool, bool, int, string[]) result = (designer.IsFilled, designer.IsModified, designer.ToDocument(filled: true).CountPages(), shown);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(filled);
		Assert.False(modified);
		Assert.Equal(1, pages);
		Assert.Contains(texts, text => text.Contains(model, StringComparison.Ordinal));
		Assert.DoesNotContain("Paths not in the model", texts);
	}

	[Fact]
	public async Task GivenAnExampleOpenWhenABlankPageIsStartedThenItsModelGoesButTheUsersOwnStays()
	{
		// Arrange
		string folder = Directory.CreateTempSubdirectory("Latiprimere.Designer.Tests").FullName;
		string own = Path.Combine(folder, "own.lpdm");
		File.WriteAllText(own, "{}");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		FakeDialogs dialogs = new FakeDialogs { Starter = Starter.All[1], ModelPath = own };
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);

		try
		{
			// Act
			await window.NewCommand.ExecuteAsync(null);
			string name = window.DocumentName;
			dialogs.Starter = Starter.Blank;
			await window.NewCommand.ExecuteAsync(null);
			await window.OpenModelDescriptionCommand.ExecuteAsync(null);
			await window.NewCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("Invoice", name);
			Assert.Equal("Untitled", window.DocumentName);
			Assert.Equal(["clear", "model invoice.lpdm", "sample invoice.json", "clear", "model own.lpdm"], designer.Read);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[Fact]
	public async Task GivenChangesNotSavedWhenNewIsCancelledThenNothingIsAskedAboutThem()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface();
		FakeDialogs dialogs = new FakeDialogs { Starter = null };
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);
		designer.Change();

		// Act
		await window.NewCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(0, dialogs.UnsavedAsked);
		Assert.Equal(0, designer.Opened);
	}

	[Fact]
	public async Task GivenTheNewWindowWhenAnArrowAndEnterArePressedThenItClosesWithTheInvoice()
	{
		// Act
		(string?[] names, string?[] help, bool pictures, Starter? chosen) = await headless.Session.Dispatch(
			async () =>
			{
				Window owner = new Window();
				owner.Show();
				NewDocumentWindow window = new NewDocumentWindow();
				Task<Starter?> result = window.ShowDialog<Starter?>(owner);
				Dispatcher.UIThread.RunJobs();

				ListBoxItem[] items = window.GetVisualDescendants().OfType<ListBoxItem>().ToArray();
				string?[] titles = items.Select(AutomationProperties.GetName).ToArray();
				string?[] hints = items.Select(AutomationProperties.GetHelpText).ToArray();
				bool drawn = window.GetVisualDescendants().OfType<Image>().Select(image => image.Source is not null).SequenceEqual([false, true, true, true]);
				window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
				window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
				Dispatcher.UIThread.RunJobs();
				Assert.True(result.IsCompleted);
				Starter? picked = await result;
				owner.Close();

				return (titles, hints, drawn, picked);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["Blank", "Invoice", "Packing slip", "Label"], names);
		Assert.All(help, Assert.NotNull);
		Assert.True(pictures);
		Assert.Same(Starter.All[1], chosen);
	}
}
