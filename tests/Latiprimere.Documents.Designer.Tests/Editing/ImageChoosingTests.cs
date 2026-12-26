using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Choosing an image's picture to embed, and taking it away (ADR 0081, D7 as amended on 2026-12-20), with a stand-in
/// for the system's file picker.
/// </summary>
public sealed class ImageChoosingTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>Where a new image's own element is, in its size, first in the content.</summary>
	private static readonly ElementPath Image = ImageChoosingTests.Content.Child(0).Child(0);

	[Fact]
	public void GivenAnImageWhenItsPropertiesAreListedThenChooseImageComesFirstAndRemoveOnlyWithAPicture()
	{
		// Arrange
		DesignDocument document = ImageChoosingTests.WithNewImage();
		DesignDocument pictured = document.With(ImageChoosingTests.Image, new ImageElement { Image = SampleImages.Wide() });

		// Act
		ActionDesignProperty[] buttons = ElementProperties.For(document, ImageChoosingTests.Image).OfType<ActionDesignProperty>().ToArray();

		// Assert
		Assert.Equal([DesignerStrings.ActionChooseImage, DesignerStrings.ActionRemoveImage], buttons.Select(button => button.Name));
		Assert.True(buttons[0].IsMain);
		Assert.True(buttons[0].CanRun(document));
		Assert.False(buttons[1].CanRun(document));
		Assert.True(buttons[1].CanRun(pictured));
	}

	[Fact]
	public async Task GivenAPictureChosenWhenTheButtonIsPressedThenItsEmbeddedInPlaceOfThePlaceholderAndSaved()
	{
		// Arrange
		byte[] png = SampleImages.WidePng();
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(ImageChoosingTests.WithNewImage()) { ImagePicker = new FakeImagePicker(png) };
		designer.Choose(ImageChoosingTests.Image);

		// Act
		await ImageChoosingTests.Press(designer, DesignerStrings.ActionChooseImage);

		// Assert: the picture, no placeholder, still chosen, and in the template's file when it's saved
		ImageElement image = Assert.IsType<ImageElement>(designer.Document.Get(ImageChoosingTests.Image));
		Assert.Equal(4, image.Image!.PixelWidth);
		Assert.Null(image.ImagePlaceholder);
		Assert.Equal(ImageChoosingTests.Image, designer.Canvas.Selected);
		Assert.True(ImageChoosingTests.Button(designer, DesignerStrings.ActionRemoveImage).CanRun);

		using MemoryStream saved = new MemoryStream();
		designer.Document.ToTemplate().Save(saved);
		saved.Position = 0;
		DesignDocument opened = DesignDocument.FromTemplate(DocumentTemplate.Load(saved));
		Assert.Equal(4, Assert.IsType<ImageElement>(opened.Get(ImageChoosingTests.Image)).Image!.PixelWidth);
	}

	[Fact]
	public async Task GivenThePickerCancelledOrABadFileWhenChoosingThenNothingChangesAndABadFileSaysWhy()
	{
		// Arrange
		DesignDocument document = ImageChoosingTests.WithNewImage();
		DocumentDesignerViewModel cancelled = new DocumentDesignerViewModel(document) { ImagePicker = new FakeImagePicker(null) };
		DocumentDesignerViewModel bad = new DocumentDesignerViewModel(document) { ImagePicker = new FakeImagePicker([1, 2, 3]) };
		cancelled.Choose(ImageChoosingTests.Image);
		bad.Choose(ImageChoosingTests.Image);

		// Act
		await ImageChoosingTests.Press(cancelled, DesignerStrings.ActionChooseImage);
		await ImageChoosingTests.Press(bad, DesignerStrings.ActionChooseImage);

		// Assert
		Assert.Same(document, cancelled.Document);
		Assert.Null(cancelled.EditError);
		Assert.Same(document, bad.Document);
		Assert.NotNull(bad.EditError);
	}

	[Fact]
	public async Task GivenAnImageWithAPictureWhenRemovedThenThePlaceholderANewImageHasComesBack()
	{
		// Arrange
		DesignDocument document = ImageChoosingTests.WithNewImage().With(ImageChoosingTests.Image, new ImageElement { Image = SampleImages.Wide(), Fit = ImageFit.Cover });
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);
		designer.Choose(ImageChoosingTests.Image);

		// Act
		await ImageChoosingTests.Press(designer, DesignerStrings.ActionRemoveImage);

		// Assert: its fit kept
		ImageElement image = Assert.IsType<ImageElement>(designer.Document.Get(ImageChoosingTests.Image));
		Assert.Null(image.Image);
		Assert.Equal(Placeholder.For("Image"), image.ImagePlaceholder);
		Assert.Equal(ImageFit.Cover, image.Fit);
		Assert.False(ImageChoosingTests.Button(designer, DesignerStrings.ActionRemoveImage).CanRun);
	}

	[Fact]
	public void GivenAPictureWhenANewImageIsMadeWithItThenItsSizedAsANewImageWithNoPlaceholder()
	{
		// Act
		DocumentElement made = NewElements.Image(SampleImages.Wide());

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(made);
		Assert.Equal(40, size.Width!.Value.Millimeters, 6);
		ImageElement image = Assert.IsType<ImageElement>(size.Content);
		Assert.NotNull(image.Image);
		Assert.Null(image.ImagePlaceholder);
	}

	/// <summary>
	/// Makes the sample with a new image first in its content, as the toolbox makes one.
	/// </summary>
	/// <returns>The document.</returns>
	internal static DesignDocument WithNewImage()
	{
		return EditCommands.InsertInto(SampleDocuments.Containers(), ImageChoosingTests.Content, 0, NewElements.Make(NewElementKind.Image)).Document;
	}

	/// <summary>
	/// Finds a button in the properties panel.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="name">Its words.</param>
	/// <returns>Its editor.</returns>
	private static ActionPropertyEditorViewModel Button(DocumentDesignerViewModel designer, string name)
	{
		return designer.PropertyGroups.SelectMany(group => group.Editors).OfType<ActionPropertyEditorViewModel>().Single(editor => editor.Name == name);
	}

	/// <summary>
	/// Presses a button in the properties panel.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="name">Its words.</param>
	/// <returns>A task for it.</returns>
	private static Task Press(DocumentDesignerViewModel designer, string name)
	{
		return ImageChoosingTests.Button(designer, name).RunCommand.ExecuteAsync(null);
	}
}
