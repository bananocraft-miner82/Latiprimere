using Latiprimere.Demo.ViewModels.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class ImageHeaderTests
{
	[Fact]
	public void GivenAPngWhenReadThenGivesItsSizeFromItsHeader()
	{
		// Arrange
		byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 2, 0, 0, 0, 1, 0];

		// Act
		(int Width, int Height)? size = ImageHeader.TryRead(png);

		// Assert
		Assert.Equal((512, 256), size);
	}

	[Fact]
	public void GivenAJpegWhenReadThenGivesItsSizeFromItsFrameHeader()
	{
		// Arrange: start of image, an APP0 segment of 4 bytes, then a baseline frame of 640 by 480
		byte[] jpeg =
		[
			0xFF, 0xD8,
			0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00,
			0xFF, 0xC0, 0x00, 0x11, 0x08, 0x01, 0xE0, 0x02, 0x80, 0x03,
		];

		// Act
		(int Width, int Height)? size = ImageHeader.TryRead(jpeg);

		// Assert
		Assert.Equal((640, 480), size);
	}

	[Fact]
	public void GivenSomethingElseWhenReadThenGivesNoSize()
	{
		// Arrange
		byte[] gif = "GIF89a"u8.ToArray();

		// Act
		(int Width, int Height)? size = ImageHeader.TryRead(gif);

		// Assert
		Assert.Null(size);
	}
}
