using System.Text;
using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Whole documents written as PDF and rendered by PDFium, so PDF's own reader checks the pages: their number and size,
/// headers and footers on each, backgrounds and borders where the layout put them, and the document's information
/// (ADR 0078, D12).
/// </summary>
public sealed class DocumentRenderingTests
{
	private static readonly Color HeaderColor = Color.FromRgb(0x1F, 0x4E, 0x79);

	[Fact]
	public void GivenADocumentOfSeveralPagesWhenRenderedThenEachHasItsHeaderAndFooterAndPdfiumCountsThem()
	{
		// Arrange
		Document document = DocumentRenderingTests.PackingSlip(lines: 120);
		PageSettings page = document.Page;

		// Act
		byte[] pdf = document.ToPdf();

		// Assert
		int count = document.CountPages();
		Assert.True(count >= 2);
		Assert.Equal(count, RenderedPage.CountPages(pdf));

		for (int index = 0; index < count; index++)
		{
			RenderedPage rendered = RenderedPage.FromPdf(pdf, index, page.Width.Points, page.Height.Points);

			// The header's background, inside the top margin, and its white text
			int marginTop = (int)(page.Margins.Top.Points * rendered.Scale);
			int marginLeft = (int)(page.Margins.Left.Points * rendered.Scale);
			Assert.Equal((0x1F, 0x4E, 0x79), rendered.GetRgb(rendered.Width - marginLeft - 4, marginTop + 4));
			Assert.Equal((255, 255, 255), rendered.GetRgb(rendered.Width - (marginLeft / 2), marginTop + 4));

			// The footer's page number, just above the bottom margin
			int footerBottom = rendered.Height - (int)(page.Margins.Bottom.Points * rendered.Scale);
			Assert.NotNull(rendered.FindInk(footerBottom - (12 * rendered.Scale), footerBottom));
		}
	}

	[Fact]
	public void GivenABorderWhenRenderedThenItsLinesAreWhereTheLayoutPutThem()
	{
		// Arrange — a 2-point border around a box 40 points tall, 10 points in
		Document document = Document.Create(PageSettings.For(MediaSize.A6).WithMargins(Length.FromPoints(10)), builder => builder.Content(content =>
			content.Border(Length.FromPoints(2)).Height(Length.FromPoints(40)).Text("Boxed")));

		// Act
		RenderedPage rendered = RenderedPage.FromPdf(document.ToPdf(), 0, document.Page.Width.Points, document.Page.Height.Points, scale: 4);

		// Assert — the top, left and bottom sides dark, the bottom below the box 40 points tall; inside the box light
		Assert.True(rendered.IsDark(100 * 4, (10 * 4) + 4));
		Assert.True(rendered.IsDark((10 * 4) + 4, 30 * 4));
		Assert.True(rendered.IsDark(100 * 4, ((10 + 2 + 40) * 4) + 4));
		Assert.Equal((255, 255, 255), rendered.GetRgb(100 * 4, 40 * 4));
	}

	[Fact]
	public void GivenTheDocumentsInformationWhenWrittenThenThePdfCarriesIt()
	{
		// Arrange
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder =>
		{
			builder.Information(title: "Packing slip 1234", author: "Warehouse", subject: "Order 1234");
			builder.Content(content => content.Text("Hello"));
		});

		// Act
		string pdf = Encoding.Latin1.GetString(document.ToPdf());

		// Assert
		Assert.Contains("/Title (Packing slip 1234)", pdf, StringComparison.Ordinal);
		Assert.Contains("/Author (Warehouse)", pdf, StringComparison.Ordinal);
		Assert.Contains("/Subject (Order 1234)", pdf, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenADocumentWhenGivenToPrintThenItIsAPdfThatCanBeReadAgain()
	{
		// Arrange
		Document document = DocumentRenderingTests.PackingSlip(lines: 3);

		// Act
		PrintContent content = document.ToPrintContent();

		// Assert
		Assert.Equal(DocumentFormat.Pdf, content.Format);
		Assert.True(content.Content.CanSeek);
		Assert.Equal(document.ToPdf(), DocumentRenderingTests.ReadAll(content.Content));
		content.Content.Position = 0;
		Assert.Equal(document.ToPdf(), DocumentRenderingTests.ReadAll(content.Content));
	}

	[Fact]
	public void GivenAStreamThatCantSeekWhenWrittenThenThePdfIsTheSame()
	{
		// Arrange
		Document document = DocumentRenderingTests.PackingSlip(lines: 60);
		using MemoryStream target = new MemoryStream();
		using ForwardOnlyStream output = new ForwardOnlyStream(target);

		// Act
		document.WritePdf(output);

		// Assert
		Assert.Equal(document.ToPdf(), target.ToArray());
	}

	/// <summary>
	/// Makes a packing slip: a coloured header with a title on the right, numbered lines of content, and page numbers.
	/// </summary>
	/// <param name="lines">How many lines of content.</param>
	/// <returns>The document.</returns>
	private static Document PackingSlip(int lines)
	{
		return Document.Create(PageSettings.For(MediaSize.A5), builder =>
		{
			builder.Header(header => header.Background(DocumentRenderingTests.HeaderColor).Padding(Length.FromMillimeters(2)).StackHorizontally(row =>
			{
				row.Item().Text("Latiprimere Ltd", TextStyle.Default.WithColor(Color.White));
				row.AutoItem().Text("Packing slip", TextStyle.Default.WithSize(16).Bold().WithColor(Color.White));
			}));
			builder.Content(content =>
			{
				content.Spacing(Length.FromMillimeters(4));

				for (int number = 1; number <= lines; number++)
				{
					content.StackHorizontally(row =>
					{
						row.Item().Text("Item " + number);
						row.Item(Length.FromMillimeters(20)).AlignRight().Text(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
					});
				}
			});
			builder.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
		});
	}

	/// <summary>
	/// Reads a stream to its end.
	/// </summary>
	private static byte[] ReadAll(Stream stream)
	{
		using MemoryStream copy = new MemoryStream();
		stream.CopyTo(copy);

		return copy.ToArray();
	}

	/// <summary>
	/// A stream that can only be written forward, as a network stream is.
	/// </summary>
	/// <param name="inner">Where the bytes go.</param>
	private sealed class ForwardOnlyStream(Stream inner) : Stream
	{
		public override bool CanRead
		{
			get
			{
				return false;
			}
		}

		public override bool CanSeek
		{
			get
			{
				return false;
			}
		}

		public override bool CanWrite
		{
			get
			{
				return true;
			}
		}

		public override long Length
		{
			get
			{
				throw new NotSupportedException();
			}
		}

		public override long Position
		{
			get
			{
				throw new NotSupportedException();
			}

			set
			{
				throw new NotSupportedException();
			}
		}

		public override void Flush()
		{
			inner.Flush();
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			inner.Write(buffer, offset, count);
		}
	}
}
