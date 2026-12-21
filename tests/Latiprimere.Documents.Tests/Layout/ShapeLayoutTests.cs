using System.Buffers.Binary;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Latiprimere.Ipp.Tests.Documents;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Where images, lines, boxes and ellipses are placed and how large (ADR 0078, D5 and D7), on a page 200 points wide
/// with no margins. The test image is 64 by 48 pixels, so three quarters as tall as it is wide.
/// </summary>
public sealed class ShapeLayoutTests
{
	private const double Width = 200;  // The page's width, in points
	private const double Height = 300; // Its height, in points

	private static readonly Color Red = Color.FromRgb(255, 0, 0);

	[Fact]
	public void GivenAnImageWhenLaidOutThenItIsAsWideAsItsSpaceAndKeepsItsShape()
	{
		// Arrange
		DocumentImage image = ShapeLayoutTests.Quadrants();

		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content =>
		{
			content.Image(image);
			content.Text("After");
		});

		// Assert
		ImageCommand command = Assert.Single(page.Commands.OfType<ImageCommand>());
		Assert.Equal(new ImageCommand(image, 0, 0, 200, 150, null), command);
		Assert.Equal(150, LaidOut.Lines(page)[0].Top, 9);
	}

	[Fact]
	public void GivenAnImageInABoxOfFixedHeightWhenContainedThenItIsMadeSmallerToFit()
	{
		// Arrange
		DocumentImage image = ShapeLayoutTests.Quadrants();

		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content => content.Height(Length.FromPoints(30)).Image(image));

		// Assert
		ImageCommand command = Assert.Single(page.Commands.OfType<ImageCommand>());
		Assert.Equal((40.0, 30.0), (command.Width, command.Height));
	}

	[Fact]
	public void GivenAnImageInABoxOfFixedHeightWhenItCoversThenItFillsTheBoxCentredAndIsCutAtItsEdges()
	{
		// Arrange
		DocumentImage image = ShapeLayoutTests.Quadrants();

		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content => content.Height(Length.FromPoints(50)).Image(image, ImageFit.Cover));

		// Assert — 200 wide makes it 150 tall, 50 above and below the box
		ImageCommand command = Assert.Single(page.Commands.OfType<ImageCommand>());
		Assert.Equal(new ImageCommand(image, 0, -50, 200, 150, (0, 0, 200, 50)), command);
	}

	[Fact]
	public void GivenAnImageInABoxOfFixedHeightWhenStretchedThenItTakesTheBoxsSize()
	{
		// Arrange
		DocumentImage image = ShapeLayoutTests.Quadrants();

		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content => content.Height(Length.FromPoints(50)).Image(image, ImageFit.Stretch));

		// Assert
		Assert.Equal(new ImageCommand(image, 0, 0, 200, 50, null), Assert.Single(page.Commands.OfType<ImageCommand>()));
	}

	[Fact]
	public void GivenAnImageTallerThanTheRoomLeftWhenLaidOutThenItMovesToTheNextPageWhole()
	{
		// Arrange — 280 points of spacer leave 20; the image needs 150
		DocumentImage image = ShapeLayoutTests.Quadrants();
		Document document = Document.Create(LaidOut.Page(ShapeLayoutTests.Width, ShapeLayoutTests.Height), builder => builder.Content(content =>
		{
			content.Spacer(Length.FromPoints(280));
			content.Image(image);
		}));

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.Empty(pages[0].Commands.OfType<ImageCommand>());
		Assert.Equal(0, Assert.Single(pages[1].Commands.OfType<ImageCommand>()).Y);
	}

	[Fact]
	public void GivenAnImageTurnedByItsOrientationWhenReadThenItsSizeIsAsShown()
	{
		// Arrange — orientation 6: stored 64 across, shown turned a quarter, 48 across
		byte[] jpeg = ImageTestData.InsertSegment(ImageTestData.QuadrantsJpeg(), 0xE1, [.. "Exif\0\0"u8, .. ImageTestData.Exif(6)]);

		// Act
		DocumentImage image = DocumentImage.FromBytes(jpeg);

		// Assert
		Assert.Equal((48, 64), (image.PixelWidth, image.PixelHeight));
	}

	[Fact]
	public void GivenBytesThatArentAnImageWhenReadThenThrowsArgumentException()
	{
		// Act
		Action read = () => DocumentImage.FromBytes([1, 2, 3, 4]);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Equal("data", exception.ParamName);
	}

	[Fact]
	public void GivenAStreamThatIsntAnImageWhenReadThenItIsRefusedFromItsStartWithoutReadingTheRest()
	{
		// Arrange — zeros without end, as a hostile upload could send
		EndlessStream stream = new EndlessStream([]);

		// Act
		Action read = () => DocumentImage.FromStream(stream);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Equal("stream", exception.ParamName);
		Assert.True(stream.BytesRead < 1024 * 1024, $"{stream.BytesRead} bytes were read");
	}

	[Fact]
	public void GivenAStreamOfAPngDeclaringTooManyPixelsWhenReadThenItIsRefusedFromItsHeader()
	{
		// Arrange — a PNG's signature and a header declaring 200,000 pixels across, then zeros without end
		byte[] start = PngTestEncoder.Encode(1, 1, 2, 8, (x, y) => [0, 0, 0])[..24];
		BinaryPrimitives.WriteInt32BigEndian(start.AsSpan(16), 200_000);
		EndlessStream stream = new EndlessStream(start);

		// Act
		Action read = () => DocumentImage.FromStream(stream);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("200000", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
		Assert.True(stream.BytesRead < 1024 * 1024, $"{stream.BytesRead} bytes were read");
	}

	[Fact]
	public void GivenAPngWhoseDataIsDamagedWhenReadThenThrowsArgumentExceptionNow()
	{
		// Arrange — the image data cut short, its chunks still whole
		byte[] png = PngTestEncoder.Encode(64, 48, 2, 8, ImageTestData.Quadrant, chunks: null, imageChunkSize: 100);
		byte[] damaged = ShapeLayoutTests.TruncateImageData(png);

		// Act
		Action read = () => DocumentImage.FromBytes(damaged);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.IsType<PrintException>(exception.InnerException);
	}

	[Fact]
	public void GivenAHorizontalLineWhenLaidOutThenItRunsAcrossThroughTheMiddleOfItsThickness()
	{
		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content =>
		{
			content.HorizontalLine(Length.FromPoints(2), ShapeLayoutTests.Red, LineStyle.Dashed);
			content.Text("After");
		});

		// Assert
		Assert.Equal(new LineCommand(0, 1, 200, 1, 2, ShapeLayoutTests.Red, LineStyle.Dashed, LineCap.Butt), Assert.Single(page.Commands.OfType<LineCommand>()));
		Assert.Equal(2, LaidOut.Lines(page)[0].Top, 9);
	}

	[Fact]
	public void GivenAVerticalLineInARowWhenLaidOutThenItIsAsTallAsTheRow()
	{
		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content => content.StackHorizontally(row =>
		{
			row.Item().Text(LaidOut.NumberedLines(3));
			row.AutoItem().VerticalLine();
			row.Item().Text("Right");
		}));

		// Assert — 3 lines of 12 points; the line takes 1 point of the row's width
		LineCommand line = Assert.Single(page.Commands.OfType<LineCommand>());
		Assert.Equal((0.0, 36.0), (line.Y1, line.Y2));
		Assert.Equal(line.X1 + 0.5, LaidOut.Lines(page).Single(text => text.Text == "Right").Left, 4);
	}

	[Fact]
	public void GivenABoxWithAHeightWhenLaidOutThenItFillsItsSpaceAndItsCornersAreKeptToHalfItsSide()
	{
		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content => content.Height(Length.FromPoints(20)).Box(fill: ShapeLayoutTests.Red, cornerRadius: Length.FromPoints(50)));

		// Assert
		ShapeCommand shape = Assert.Single(page.Commands.OfType<ShapeCommand>());
		Assert.Equal(new ShapeCommand(false, 0, 0, 200, 20, ShapeLayoutTests.Red, null, 1, LineStyle.Solid, 10), shape);
	}

	[Fact]
	public void GivenABoxWithNoHeightInAColumnWhenLaidOutThenItHasNone()
	{
		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content =>
		{
			content.Box(fill: ShapeLayoutTests.Red);
			content.Text("After");
		});

		// Assert
		Assert.Empty(page.Commands.OfType<ShapeCommand>());
		Assert.Equal(0, LaidOut.Lines(page)[0].Top, 9);
	}

	[Fact]
	public void GivenAnEllipseInAPlacedItemWhenLaidOutThenItFillsTheItem()
	{
		// Act
		PageLayout page = ShapeLayoutTests.LayOut(content => content.Absolute(area =>
			area.At(Length.FromPoints(10), Length.FromPoints(20), Length.FromPoints(30), Length.FromPoints(30)).Ellipse(stroke: Color.Black, strokeThickness: Length.FromPoints(2))));

		// Assert
		Assert.Equal(new ShapeCommand(true, 10, 20, 30, 30, null, Color.Black, 2, LineStyle.Solid, 0), Assert.Single(page.Commands.OfType<ShapeCommand>()));
	}

	[Theory]
	[MemberData(nameof(ShapeLayoutTests.InvalidShapes))]
	public void GivenAShapeOutOfRangeWhenTheDocumentIsMadeThenThrowsArgumentException(DocumentElement element, string expected)
	{
		// Act
		Action create = () => Document.Create(LaidOut.Page(ShapeLayoutTests.Width, ShapeLayoutTests.Height), builder => builder.Content(content => content.Element(element)));

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Gets shapes out of range, with words their messages hold.
	/// </summary>
	/// <returns>The shapes and words.</returns>
	public static TheoryData<DocumentElement, string> InvalidShapes()
	{
		return new TheoryData<DocumentElement, string>
		{
			{ new LineElement { Thickness = Length.FromPoints(-1) }, "thickness of a line" },
			{ new LineElement { Style = (LineStyle)7 }, "style of a line" },
			{ new BoxElement { CornerRadius = Length.FromPoints(-1) }, "corner radius" },
			{ new EllipseElement { StrokeThickness = Length.FromPoints(-1) }, "ellipse" },
			{ new ImageElement { Image = null! }, "image" },
		};
	}

	/// <summary>
	/// Makes the 64 by 48 quadrant image.
	/// </summary>
	/// <returns>The image.</returns>
	internal static DocumentImage Quadrants()
	{
		return DocumentImage.FromBytes(PngTestEncoder.Encode(64, 48, 2, 8, ImageTestData.Quadrant));
	}

	/// <summary>
	/// Lays a one-page document out.
	/// </summary>
	private static PageLayout LayOut(Action<VerticalStackBuilder> build)
	{
		Document document = Document.Create(LaidOut.Page(ShapeLayoutTests.Width, ShapeLayoutTests.Height), builder => builder.Content(build));

		return Assert.Single(document.Pages);
	}

	/// <summary>
	/// Cuts a PNG's image data short and puts its chunks back together, their checksums right, so only decompressing
	/// it finds the damage.
	/// </summary>
	private static byte[] TruncateImageData(byte[] png)
	{
		using MemoryStream output = new MemoryStream();
		output.Write(png, 0, 8);
		int offset = 8;
		bool cut = false;

		while (offset < png.Length)
		{
			int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
			string type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
			byte[] data = png.AsSpan(offset + 8, length).ToArray();
			offset += 12 + length;

			if (type == "IDAT")
			{
				if (cut)
				{
					continue;
				}

				cut = true;
				data = data[..(data.Length / 2)];
			}

			PngTestEncoder.WriteChunk(output, type, data);
		}

		return output.ToArray();
	}
}
