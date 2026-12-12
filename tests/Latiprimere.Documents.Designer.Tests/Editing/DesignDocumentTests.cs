using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Opening and saving templates (ADR 0081, D4): a template opened and saved without a change is the same file, its
/// model's name and culture kept.
/// </summary>
public sealed class DesignDocumentTests
{
	[Fact]
	public void GivenAFileOfTheFirstFormatVersionWhenOpenedAndSavedUnchangedThenTheFileIsTheSame()
	{
		// Arrange
		DocumentTemplate template = SampleDocuments.PackingSlip();

		// Act
		DocumentTemplate saved = DesignDocument.FromTemplate(template).ToTemplate();

		// Assert
		Assert.Equal(DesignDocumentTests.Save(template), DesignDocumentTests.Save(saved));
		Assert.Equal(template.ModelName, saved.ModelName);
		Assert.Equal(template.Culture, saved.Culture);
	}

	[Fact]
	public void GivenADocumentWithAModelAndCultureWhenSavedAndLoadedThenBothAreKept()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		DocumentTemplate loaded = DocumentTemplate.Load(new MemoryStream(DesignDocumentTests.Save(document.ToTemplate())));

		// Assert
		Assert.Equal("Order", loaded.ModelName);
		Assert.Equal(CultureInfo.GetCultureInfo("nl-NL"), loaded.Culture);
		Assert.Equal(DesignDocumentTests.Save(document.ToTemplate()), DesignDocumentTests.Save(DesignDocument.FromTemplate(loaded).ToTemplate()));
	}

	[Fact]
	public void GivenAPartWithTextTheFontsLackWhenValidatedThenItIsRefused()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers() with { Header = SampleDocuments.Text("Ā") };

		// Act
		void act()
		{
			document.Validate(DesignPart.Header);
		}

		// Assert
		Assert.ThrowsAny<ArgumentException>(act);
	}

	private static byte[] Save(DocumentTemplate template)
	{
		using MemoryStream stream = new MemoryStream();
		template.Save(stream);

		return stream.ToArray();
	}
}
