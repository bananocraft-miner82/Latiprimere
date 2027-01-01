using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Latiprimere.Dialogs.Avalonia.Previewing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests;

/// <summary>
/// The preview in a window: it opens the document with its properties, turns its pages, and closes it with the window.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class PrintPreviewViewTests(HeadlessSessionFixture headless)
{
	/// <summary>Portrait A4, in points.</summary>
	private static readonly PageSize A4 = new PageSize(595.28, 841.89);

	/// <summary>Draws documents of two pages.</summary>
	private readonly QuadrantRasterizer rasterizer = new QuadrantRasterizer(PrintPreviewViewTests.A4, PrintPreviewViewTests.A4);

	[Fact]
	public async Task GivenAWindowWhenShownAndClosedThenTheDocumentIsOpenedOnceAndClosed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintPreviewView view = this.MakeView();
			Window window = new Window { Width = 400, Height = 500, Content = view };

			// Act
			window.Show();
			await view.Loader.Work;
			int pages = view.PageCount;
			PagePicture? picture = view.GetVisualDescendants().OfType<PageView>().Single().Picture;
			window.Close();
			await view.Loader.Work;

			// Assert
			Assert.Equal(2, pages);
			Assert.NotNull(picture);
			Assert.Single(this.rasterizer.Documents);
			Assert.True(this.rasterizer.Opened!.IsDisposed);
			Assert.Equal(0, view.PageCount);
		});
	}

	[Fact]
	public async Task GivenABindingWithoutOptionsWhenShownThenTheDefaultsAreUsed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintPreviewView view = this.MakeView();

			// Act
			view.SetValue(PrintPreviewView.OptionsProperty, null!); // As a binding can, whatever the type says

			// Assert
			Assert.Same(PrintOptions.Default, view.Options);
			await view.Loader.Work;
		});
	}

	[Fact]
	public async Task GivenPagesWhenTurnedByButtonAndKeyThenThePageNumberFollows()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintPreviewView view = this.MakeView();
			Window window = new Window { Width = 400, Height = 500, Content = view };
			window.Show();
			await view.Loader.Work;
			Button[] buttons = [.. view.GetVisualDescendants().OfType<Button>()];

			// Act
			buttons[1].Focus();
			window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
			int afterButton = view.PageNumber;
			await view.Loader.Work;
			buttons[0].Focus();
			window.KeyPressQwerty(PhysicalKey.PageUp, RawInputModifiers.None);
			int afterKey = view.PageNumber;
			await view.Loader.Work;
			view.PageNumber = 7;
			int pastTheEnd = view.PageNumber;
			await view.Loader.Work;
			window.Close();

			// Assert
			Assert.Equal((2, 1, 2), (afterButton, afterKey, pastTheEnd));
		});
	}

	[Theory]
	[InlineData(1, PhysicalKey.PageUp, 1)]
	[InlineData(0, PhysicalKey.PageDown, 2)]
	public async Task GivenTheLastButtonPressWhenItIsSwitchedOffThenTheKeyboardStillTurnsPages(int button, PhysicalKey key, int expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — two pages, so either button is switched off after one press
			PrintPreviewView view = this.MakeView();
			view.PageNumber = button == 0 ? 2 : 1;
			Window window = new Window { Width = 400, Height = 500, Content = view };
			window.Show();
			await view.Loader.Work;
			Button pressed = view.GetVisualDescendants().OfType<Button>().ElementAt(button);
			pressed.Focus(NavigationMethod.Tab);

			// Act — held, so pressed again once it is off
			window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
			window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
			await view.Loader.Work;
			int turned = view.PageNumber;
			(bool isOn, object? focused) = (pressed.IsEffectivelyEnabled, window.FocusManager?.GetFocusedElement());
			window.KeyPressQwerty(key, RawInputModifiers.None);
			int back = view.PageNumber;
			await view.Loader.Work;
			window.Close();

			// Assert
			Assert.False(isOn);
			Assert.IsType<PageView>(focused);
			Assert.Equal((3 - expected, expected), (turned, back));
		});
	}

	[Fact]
	public async Task GivenAPageWhenShownThenAScreenReaderIsToldOfThePictureAndWhichPageItIs()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintPreviewView view = this.MakeView();
			Window window = new Window { Width = 400, Height = 500, Content = view };

			// Act
			window.Show();
			await view.Loader.Work;
			AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(view.GetVisualDescendants().OfType<PageView>().Single());

			// Assert
			Assert.True(peer.IsControlElement());
			Assert.Equal((AutomationControlType.Image, DialogStrings.PreviewName), (peer.GetAutomationControlType(), peer.GetName()));
			Assert.Equal(DialogStrings.FormatPreviewPage(1, 2), peer.GetHelpText());
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAViewTakenOutAndPutBackWhenShownThenItOpensTheSamePageAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — as when another tab is chosen
			PrintPreviewView view = this.MakeView();
			Window window = new Window { Width = 400, Height = 500, Content = view };
			window.Show();
			await view.Loader.Work;
			view.PageNumber = 2;
			await view.Loader.Work;

			// Act
			window.Content = null;
			await view.Loader.Work;
			bool isClosed = this.rasterizer.Documents.All(document => document.IsDisposed);
			window.Content = view;
			await view.Loader.Work;

			// Assert
			Assert.True(isClosed);
			Assert.Equal((2, 2), (view.PageNumber, view.PageCount));
			Assert.NotNull(view.Loader.Picture);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAFailureWhenShownThenTheAppCanReadIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			InvalidOperationException failure = new InvalidOperationException("The invoice is gone.");
			PrintPreviewView view = this.MakeView();
			view.Source = PrintSource.Create((_, _) => throw failure);
			Window window = new Window { Width = 400, Height = 500, Content = view };

			// Act
			window.Show();
			await view.Loader.Work;

			// Assert
			Assert.Same(failure, view.Error);
			Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), text => text.IsVisible && text.Text == failure.Message);
			window.Close();
		});
	}

	/// <summary>Makes a preview of a document of two pages.</summary>
	private PrintPreviewView MakeView()
	{
		return new PrintPreviewView
		{
			Preview = new PrintPreview(this.rasterizer),
			Source = PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream([1, 2, 3]))),
			Printer = new OfficePrinter()
		};
	}
}
