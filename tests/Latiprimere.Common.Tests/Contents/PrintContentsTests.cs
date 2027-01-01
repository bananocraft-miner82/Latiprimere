using System.Text;
using Xunit;

namespace Latiprimere.Common.Tests.Contents;

public sealed class PrintContentsTests
{
	[Fact]
	public void GivenEachFormatWhenMadeThenTheDocumentHasIt()
	{
		// Arrange
		DocumentFormat[] formats = Enum.GetValues<DocumentFormat>();
		using MemoryStream stream = new MemoryStream([1]);

		// Act
		PrintContent[] contents = [.. formats.Select(format => PrintContents.Create(format, stream))];

		// Assert — a format added later must be added here too
		Assert.Equal(formats, contents.Select(content => content.Format));
		Assert.All(contents, content => Assert.Same(stream, content.Content));
	}

	[Fact]
	public void GivenAnEncodingAndAPasswordWhenMadeThenEachFormatKeepsItsOwn()
	{
		// Arrange
		using MemoryStream stream = new MemoryStream([1]);

		// Act
		PrintContent pdf = PrintContents.Create(DocumentFormat.Pdf, stream, Encoding.Latin1, "secret");
		PrintContent text = PrintContents.Create(DocumentFormat.Text, stream, Encoding.Latin1, "secret");
		PrintContent plain = PrintContents.Create(DocumentFormat.Text, stream);

		// Assert
		Assert.Equal("secret", pdf.Password);
		Assert.Null(pdf.TextEncoding);
		Assert.Equal(Encoding.Latin1, text.TextEncoding);
		Assert.Null(text.Password);
		Assert.Equal(Encoding.UTF8.WebName, plain.TextEncoding?.WebName);
	}

	[Fact]
	public void GivenAFormatThisVersionDoesNotKnowWhenMadeThenItIsRefused()
	{
		// Arrange
		using MemoryStream stream = new MemoryStream();

		// Act
		Exception? refusal = Record.Exception(() => PrintContents.Create((DocumentFormat)99, stream));

		// Assert
		Assert.IsType<ArgumentOutOfRangeException>(refusal);
	}
}
