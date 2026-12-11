using System.Buffers.Binary;
using Latiprimere.Ipp.Documents;
using Latiprimere.Ipp.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Ipp.Tests.Documents;

public sealed class ImageFileReaderTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void GivenAnImageWithinTheLimitsWhenReadAllThenReturnsItsBytes(bool isSeekable)
	{
		// Arrange — isSeekable is whether the stream says how long it is (provided by InlineData above)
		byte[] jpeg = ImageTestData.QuadrantsJpeg();
		using Stream stream = isSeekable ? new MemoryStream(jpeg) : new ForwardOnlyStream(jpeg);

		// Act
		byte[] data = ImageFileReader.ReadAll(stream, DocumentFormat.Jpeg);

		// Assert
		Assert.Equal(jpeg, data);
	}

	[Fact]
	public void GivenAStreamThatSaysItIsOverTheLimitWhenReadAllThenRefusedBeforeAnythingIsRead()
	{
		// Arrange
		using PaddedStream stream = new PaddedStream([], ImageFileReader.MaxFileBytes + 1, isSeekable: true);

		// Act
		Action read = () => ImageFileReader.ReadAll(stream, DocumentFormat.Png);

		// Assert
		PrintException exception = Assert.Throws<PrintException>(read);
		Assert.Contains("up to 512 MiB", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0, stream.BytesRead);
	}

	[Fact]
	public void GivenAStreamThatCantSayHowLongItIsWhenItPassesTheLimitThenRefused()
	{
		// Arrange — a JPEG with zeros after it, past a limit of 100,000 bytes
		using PaddedStream stream = new PaddedStream(ImageTestData.QuadrantsJpeg(), 1_000_000, isSeekable: false);

		// Act
		Action read = () => ImageFileReader.ReadAll(stream, DocumentFormat.Jpeg, 100_000);

		// Assert
		PrintException exception = Assert.Throws<PrintException>(read);
		Assert.Contains("bytes or more", exception.Message, StringComparison.Ordinal);
		Assert.True(stream.BytesRead < 1_000_000, "the whole stream was read");
	}

	[Fact]
	public void GivenAPngDeclaringMoreThan300MillionPixelsWhenReadAllThenRefusedHavingReadOnlyItsStart()
	{
		// Arrange — 20,000 × 20,000 pixels declared, in a 400 MB file that can't say how long it is
		byte[] header = new byte[13];
		BinaryPrimitives.WriteInt32BigEndian(header, 20_000);
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), 20_000);
		header[8] = 8;
		header[9] = 2;

		using MemoryStream start = new MemoryStream();
		start.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
		PngTestEncoder.WriteChunk(start, "IHDR", header);
		using PaddedStream stream = new PaddedStream(start.ToArray(), 400_000_000, isSeekable: false);

		// Act
		Action read = () => ImageFileReader.ReadAll(stream, DocumentFormat.Png);

		// Assert
		PrintException exception = Assert.Throws<PrintException>(read);
		Assert.Contains("300 million", exception.Message, StringComparison.Ordinal);
		Assert.True(stream.BytesRead <= ImageFileReader.HeaderBytes, "more than the start was read");
	}

	[Fact]
	public void GivenAJpegDeclaringMoreThan300MillionPixelsWhenReadAllThenRefusedHavingReadOnlyItsStart()
	{
		// Arrange — 20,000 × 20,000 pixels declared, in a 400 MB file that can't say how long it is
		byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xC0, 0, 17, 8, 0x4E, 0x20, 0x4E, 0x20, 3, 1, 0x11, 0, 2, 0x11, 0, 3, 0x11, 0, 0xFF, 0xDA, 0, 2];
		using PaddedStream stream = new PaddedStream(jpeg, 400_000_000, isSeekable: false);

		// Act
		Action read = () => ImageFileReader.ReadAll(stream, DocumentFormat.Jpeg);

		// Assert
		PrintException exception = Assert.Throws<PrintException>(read);
		Assert.Contains("300 million", exception.Message, StringComparison.Ordinal);
		Assert.True(stream.BytesRead <= ImageFileReader.HeaderBytes, "more than the start was read");
	}

	[Fact]
	public void GivenAJpegWhoseFrameHeaderIsPastTheStartWhenReadAllThenTheWholeFileIsRead()
	{
		// Arrange — two 65,000-byte segments before the frame header, as a large colour profile would be
		byte[] profile = ImageTestData.InsertSegment(ImageTestData.QuadrantsJpeg(), 0xE2, new byte[65_000]);
		byte[] jpeg = ImageTestData.InsertSegment(profile, 0xE2, new byte[65_000]);
		using ForwardOnlyStream stream = new ForwardOnlyStream(jpeg);

		// Act
		byte[] data = ImageFileReader.ReadAll(stream, DocumentFormat.Jpeg);

		// Assert
		Assert.Equal(jpeg, data);
		Assert.Equal(64, JpegReader.Read(data).Width);
	}

	[Theory]
	[InlineData(DocumentFormat.Png)]
	[InlineData(DocumentFormat.Jpeg)]
	public void GivenAFileTooShortForItsHeaderWhenReadAllThenItIsLeftForTheReaderToRefuse(DocumentFormat format)
	{
		// Arrange — format is what the file is said to be (provided by InlineData above)
		byte[] file = [0x89, 0x50, 0xFF];
		using MemoryStream stream = new MemoryStream(file);

		// Act
		byte[] data = ImageFileReader.ReadAll(stream, format);

		// Assert
		Assert.Equal(file, data);
	}
}
