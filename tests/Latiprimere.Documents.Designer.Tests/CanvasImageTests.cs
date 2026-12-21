using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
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
/// Pictures in the designer's window (ADR 0081, D7 as amended on 2026-12-20): a new image from the toolbox puts focus
/// on <b>Choose image…</b>, and a PNG dropped on the pages from the system's file manager becomes an image there, in
/// Avalonia's headless platform.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class CanvasImageTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public async Task GivenTheImageTileWhenEnterIsPressedThenFocusGoesOnChooseImage()
	{
		// Act
		(DocumentElement inserted, string? focused) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasImageTests.Show();
				designer.ViewModel.Choose(CanvasImageTests.Content.Child(0));
				ListBox list = designer.ToolboxListForTests;
				ToolboxTileViewModel image = designer.ViewModel.Toolbox.Tiles.First(tile => tile.Kind == NewElementKind.Image);
				designer.ViewModel.Toolbox.SelectedTile = image;
				Dispatcher.UIThread.RunJobs();
				list.ContainerFromItem(image)!.Focus(NavigationMethod.Tab);
				Dispatcher.UIThread.RunJobs();

				window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
				window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
				Dispatcher.UIThread.RunJobs();
				(DocumentElement, string?) result = (
					designer.ViewModel.Document.Get(CanvasImageTests.Content.Child(1)),
					TopLevel.GetTopLevel(designer)!.FocusManager!.GetFocusedElement() is Button button ? AutomationProperties.GetName(button) : null);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.IsType<ImageElement>(Assert.IsType<SizeElement>(inserted).Content);
		Assert.Equal(DesignerStrings.ActionChooseImage, focused);
	}

	[Fact]
	public async Task GivenAPngFileWhenDroppedOnThePagesThenItBecomesAnImageThereWithThePictureEmbedded()
	{
		// Arrange: a PNG on disk, as the system's file manager drags one
		string path = Path.Combine(Path.GetTempPath(), "latiprimere-dropped-" + Guid.NewGuid().ToString("N") + ".png");
		await File.WriteAllBytesAsync(path, SampleImages.WidePng(), TestContext.Current.CancellationToken);

		try
		{
			// Act: dragged over the top of the first text, then dropped there
			(DocumentElement first, bool shown) = await headless.Session.Dispatch(
				async () =>
				{
					(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasImageTests.Show();
					IStorageFile file = await window.StorageProvider.TryGetFileFromPathAsync(path).ConfigureAwait(true) ?? throw new InvalidOperationException("No file.");
					DataTransferItem item = new DataTransferItem();
					item.SetFile(file);
					DataTransfer files = new DataTransfer();
					files.Add(item);

					designer.ViewModel.Choose(CanvasImageTests.Content.Child(0));
					Dispatcher.UIThread.RunJobs();
					Rect place = canvas.SelectedPlace()!.Value;
					Point at = canvas.TranslatePoint(new Point(place.X + 4, place.Y + 1), window)!.Value;

					window.DragDrop(at, RawDragEventType.DragEnter, files, DragDropEffects.Copy, RawInputModifiers.None);
					window.DragDrop(at, RawDragEventType.DragOver, files, DragDropEffects.Copy, RawInputModifiers.None);
					bool line = designer.ViewModel.Canvas.Pending is not null;
					window.DragDrop(at, RawDragEventType.Drop, files, DragDropEffects.Copy, RawInputModifiers.None);

					// The file is read, then the image placed
					DesignDocument before = designer.ViewModel.Document;

					for (int tries = 0; tries < 250 && ReferenceEquals(before, designer.ViewModel.Document); tries++)
					{
						Dispatcher.UIThread.RunJobs();
						await Task.Delay(20).ConfigureAwait(true);
					}

					(DocumentElement, bool) result = (designer.ViewModel.Document.Get(CanvasImageTests.Content.Child(0)), line);
					window.Close();

					return result;
				},
				TestContext.Current.CancellationToken);

			// Assert: where it would go was drawn; then, before the text, a new image with the picture and no placeholder
			Assert.True(shown);
			ImageElement image = Assert.IsType<ImageElement>(Assert.IsType<SizeElement>(first).Content);
			Assert.Equal(4, image.Image!.PixelWidth);
			Assert.Null(image.ImagePlaceholder);
		}
		finally
		{
			File.Delete(path);
		}
	}

	/// <summary>
	/// Shows the designer in a window with the sample, and waits for its pages to be drawn.
	/// </summary>
	/// <returns>The window, the designer and its canvas.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer, PageCanvas Canvas)> Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(SampleDocuments.Containers());
		PageCanvas canvas = designer.GetVisualDescendants().OfType<PageCanvas>().Single();

		for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
		{
			Dispatcher.UIThread.RunJobs();
			await Task.Delay(20).ConfigureAwait(true);
		}

		Dispatcher.UIThread.RunJobs();
		Assert.NotEmpty(designer.ViewModel.Canvas.Pages);

		return (window, designer, canvas);
	}
}
