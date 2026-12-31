using Xunit;

namespace Latiprimere.Common.Tests.Pixels;

/// <summary>
/// <see cref="JpegDensity"/>: a JPEG's size on paper, written where <see cref="JpegReader"/> and other software read it.
/// </summary>
public sealed class JpegDensityTests
{
	/// <summary>A frame of 3 by 2 pixels in grey, and the start of a scan.</summary>
	private static readonly byte[] Rest = [0xFF, 0xC0, 0, 11, 8, 0, 2, 0, 3, 1, 1, 0x11, 0, 0xFF, 0xDA, 0, 8, 1, 1, 0, 0, 63, 0, 0, 0xFF, 0xD9];

	[Fact]
	public void GivenAJpegWithADensityWhenSetThenOnlyThatChanges()
	{
		// Arrange
		byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, .. "JFIF\0"u8, 1, 1, 0, 0, 1, 0, 1, 0, 0, .. Rest];

		// Act
		byte[] made = JpegDensity.Set([.. jpeg], 300, 599.6);

		// Assert
		PageImage image = JpegReader.Read(made);
		Assert.Equal((300.0, 600.0, 3, 2), (image.DpiX, image.DpiY, image.Width, image.Height));
		Assert.Equal(jpeg[..13], made[..13]);
		Assert.Equal(jpeg[18..], made[18..]);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAJpegWithoutJfifWhenSetThenItIsPutInFirst(bool hasOther)
	{
		// Arrange — the other is an APP0 segment of another kind
		byte[] rest = hasOther ? [0xFF, 0xE0, 0, 16, .. "JFXX\0"u8, .. new byte[9], .. Rest] : Rest;

		// Act
		byte[] made = JpegDensity.Set([0xFF, 0xD8, .. rest], 1e9, 0.2);

		// Assert — as near as JFIF can hold
		PageImage image = JpegReader.Read(made);
		Assert.Equal((65535.0, 1.0, 3, 2), (image.DpiX, image.DpiY, image.Width, image.Height));
		Assert.Equal(rest, made[20..]);
	}

	[Theory]
	[InlineData(new byte[0])]
	[InlineData(new byte[] { 0xFF })]
	[InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47 })]
	public void GivenSomethingElseWhenSetThenItIsRefused(byte[] file)
	{
		// Arrange

		// Act
		Exception? failure = Record.Exception(() => JpegDensity.Set(file, 300, 300));

		// Assert
		Assert.IsType<ArgumentException>(failure);
	}

	[Theory]
	[InlineData(200, 100.0, 50.0, 200, 200)]
	[InlineData(null, 100.0, 50.0, 100, 50)]
	[InlineData(null, 0.0, 200000.0, 300, 300)]
	[InlineData(null, null, null, 300, 300)]
	public void GivenAnImageWhenItsResolutionIsAskedForThenTheKnownOneThenItsOwnThenTheUsualOneIsGiven(int? known, double? dpiX, double? dpiY, double expectedX, double expectedY)
	{
		// Arrange
		PageImage image = JpegReader.Read([0xFF, 0xD8, .. Rest]) with { DpiX = dpiX, DpiY = dpiY };

		// Act
		(double, double) resolution = image.GetResolution(known, 300);

		// Assert
		Assert.Equal((expectedX, expectedY), resolution);
	}
}
