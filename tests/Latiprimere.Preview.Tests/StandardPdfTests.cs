using System.Text;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// The PDF that Save as PDF saves, opened again in PDFium.
/// </summary>
public sealed class StandardPdfTests
{
	[Theory]
	[InlineData(DocumentFormat.Pdf, true)]
	[InlineData(DocumentFormat.Jpeg, true)]
	[InlineData(DocumentFormat.Png, true)]
	[InlineData(DocumentFormat.Text, true)]
	[InlineData(DocumentFormat.Raw, false)]
	public void GivenAFormatWhenAskedThenOnlyRawDataCannotBecomeAPdf(DocumentFormat format, bool expected)
	{
		// Arrange (provided by InlineData above)

		// Act
		bool canMake = StandardPdf.CanMake(format);

		// Assert
		Assert.Equal(expected, canMake);
	}

	[Theory]
	[InlineData(TestDocuments.ThreePages, null)]
	[InlineData(TestDocuments.LineArtWithPassword, TestDocuments.LineArtPassword)]
	[InlineData(TestDocuments.LineArtWithPassword, null)]
	public async Task GivenAPdfWhenMadeThenItIsTheSameByteForByte(string fileName, string? password)
	{
		// Arrange — read from where the stream is, and one that can't seek; a password isn't needed to copy it
		using FileStream file = TestDocuments.Open(fileName);
		using MemoryStream original = new MemoryStream();
		await file.CopyToAsync(original, TestContext.Current.CancellationToken);
		using ForwardOnlyStream stream = new ForwardOnlyStream(original.ToArray());
		PrintContent content = password is null ? PrintContent.FromPdf(stream) : PrintContent.FromPdf(stream, password);

		// Act
		using MemoryStream pdf = await StandardPdf.MakeAsync(content, PreviewTestData.A4, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(0, pdf.Position);
		Assert.Equal(original.ToArray(), pdf.ToArray());
	}

	[Theory]
	[InlineData(TestDocuments.PhotoPng, 1)]
	[InlineData(TestDocuments.PhotoJpeg, 1)]
	[InlineData(TestDocuments.TwoPagesText, 2)]
	public async Task GivenAnImageOrTextWhenMadeThenEveryPageIsOnThePaper(string fileName, int pages)
	{
		// Arrange
		using FileStream file = TestDocuments.Open(fileName);

		PrintContent content = fileName switch
		{
			TestDocuments.PhotoPng  => PrintContent.FromPng(file),
			TestDocuments.PhotoJpeg => PrintContent.FromJpeg(file),
			_                       => PrintContent.FromText(file, Encoding.UTF8)
		};

		// Act
		using MemoryStream pdf = await StandardPdf.MakeAsync(content, PreviewTestData.Letter, TestContext.Current.CancellationToken);
		using IRasterDocument document = new PdfiumRasterizer().Open(pdf);

		// Assert
		PageSize size = document.GetPageSize(0);
		Assert.Equal(pages, document.PageCount);
		Assert.Equal(612, Math.Min(size.WidthPoints, size.HeightPoints), 0.5);
		Assert.Equal(792, Math.Max(size.WidthPoints, size.HeightPoints), 0.5);
	}

	[Fact]
	public async Task GivenRawDataWhenMadeThenItIsRefused()
	{
		// Arrange
		PrintContent content = PrintContent.FromRaw(new MemoryStream([1]));

		// Act
		Exception? refused = await Record.ExceptionAsync(() => StandardPdf.MakeAsync(content, PreviewTestData.A4, TestContext.Current.CancellationToken));

		// Assert
		Assert.Equal("content", Assert.IsType<ArgumentException>(refused).ParamName);
	}

	[Fact]
	public async Task GivenACancelledTokenWhenMadeThenItStops()
	{
		// Arrange
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		// Act
		Exception? stopped = await Record.ExceptionAsync(() => StandardPdf.MakeAsync(PreviewTestData.AnyPdf(), PreviewTestData.A4, cancellation.Token));

		// Assert
		Assert.IsAssignableFrom<OperationCanceledException>(stopped);
	}
}
