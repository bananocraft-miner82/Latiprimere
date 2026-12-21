using Avalonia.Controls;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// The designer control in a window, in Avalonia's headless platform: it loads, opens a template, and gives back the
/// template it was given while nothing has changed.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class DocumentDesignerTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenATemplateWhenOpenedInTheControlThenItGivesItBackUnchanged()
	{
		// Arrange
		DocumentTemplate template = SampleDocuments.PackingSlip();

		// Act
		(bool modified, byte[] saved, int outlineParts) = await headless.Session.Dispatch(
			() =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 800 };
				window.Show();

				designer.Open(template);
				using MemoryStream stream = new MemoryStream();
				designer.ToTemplate().Save(stream);
				int parts = designer.ViewModel.Outline[0].Children.Count;
				window.Close();

				return Task.FromResult((designer.IsModified, stream.ToArray(), parts));
			},
			TestContext.Current.CancellationToken);

		// Assert
		using MemoryStream original = new MemoryStream();
		template.Save(original);
		Assert.False(modified);
		Assert.Equal(original.ToArray(), saved);
		Assert.True(outlineParts >= 1);
	}

	[Fact]
	public async Task GivenATemplateWhenMadeIntoADocumentThenItIsFilledOrShowsItsPlaceholders()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(PageSettings.For(MediaSize.A4), document => document.Content(content => content.Text(Placeholder.For("Name"))));

		// Act
		(string filled, string designed, bool shownFilled) = await headless.Session.Dispatch(
			() =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 800 };
				window.Show();

				designer.Open(template);
				designer.IsFilled = true;
				string filledText = DocumentDesignerTests.Text(designer.ToDocument(filled: true).Content);
				string designedText = DocumentDesignerTests.Text(designer.ToDocument(filled: false).Content);
				bool isFilled = designer.IsFilled;
				window.Close();

				return Task.FromResult((filledText, designedText, isFilled));
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(shownFilled);
		Assert.Equal("{{Name}}", designed);
		Assert.NotEqual(designed, filled);
		Assert.NotEmpty(filled);
	}

	/// <summary>
	/// Gives the plain text of a column of text, as laid out.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Its text.</returns>
	private static string Text(DocumentElement element)
	{
		return element switch
		{
			PanelElement column => string.Concat(column.Children().Select(DocumentDesignerTests.Text)),
			TextElement text => string.Concat(text.Runs.OfType<PlainTextRun>().Select(run => run.Text)),
			_ => string.Empty,
		};
	}
}
