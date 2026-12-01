using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Ipp.Tests.Raster;

/// <summary>
/// Pages that are black and white only (ADR 0067): rendered without smoothing where the rasteriser can, and each pixel
/// made black or white, in grey or in colour.
/// </summary>
public sealed class BiLevelRenderingTests
{
	[Fact]
	public void GivenColourPixelsWhenThresholdedThenEachIsBlackOrWhiteByItsLuma()
	{
		// Arrange — red (luma 77) and a grey of 127 are darker than half grey; green (150) and a grey of 128 aren't
		byte[] line =
		[
			0, 0, 255, 0,
			0, 255, 0, 0,
			127, 127, 127, 0,
			128, 128, 128, 0,
		];

		// Act
		BiLevelRendering.Threshold(line, RasterPixelFormat.Bgra32);

		// Assert
		byte[] expected =
		[
			0, 0, 0, 0,
			255, 255, 255, 0,
			0, 0, 0, 0,
			255, 255, 255, 0,
		];
		Assert.Equal(expected, line);
	}

	[Fact]
	public void GivenARasteriserThatCantTurnSmoothingOffWhenABandIsRenderedThenItIsRenderedSmoothedAndStillThresholded()
	{
		// Arrange — as RasterRenderOptions asks of one that can't honour a setting
		using QuadrantDocument document = new QuadrantDocument(new PageSize(100, 100));
		OptionsRefusingDocument refusing = new OptionsRefusingDocument(document);
		BiLevelRendering rendering = new BiLevelRendering(isBiLevel: true);
		RasterBand band = RasterBand.Create(100, 100, 0, 100, RasterPixelFormat.Gray8);
		byte[] pixels = new byte[band.ByteCount];

		// Act
		rendering.RenderBand(refusing, 0, band, pixels);
		rendering.RenderBand(refusing, 0, band, pixels);

		// Assert — asked once with the options, then not again; every pixel black or white
		Assert.Equal(1, refusing.Refusals);
		Assert.False(rendering.IsSharp);
		Assert.All(pixels, value => Assert.True(value is 0 or 255, $"grey {value}"));
	}

	/// <summary>
	/// A document that refuses any options but the defaults, rendering through another.
	/// </summary>
	private sealed class OptionsRefusingDocument : IRasterDocument
	{
		private readonly IRasterDocument inner; // Renders the pages

		/// <summary>
		/// Initialises a new instance of the <see cref="OptionsRefusingDocument"/> class.
		/// </summary>
		/// <param name="inner">The document that renders the pages.</param>
		internal OptionsRefusingDocument(IRasterDocument inner)
		{
			this.inner = inner;
		}

		/// <summary>Gets how many renders were refused.</summary>
		internal int Refusals { get; private set; }

		/// <inheritdoc/>
		public int PageCount
		{
			get
			{
				return this.inner.PageCount;
			}
		}

		/// <inheritdoc/>
		public PageSize GetPageSize(int pageIndex)
		{
			return this.inner.GetPageSize(pageIndex);
		}

		/// <inheritdoc/>
		public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
		{
			if (options is not null && options != RasterRenderOptions.Default)
			{
				this.Refusals++;

				throw new NotSupportedException("Smoothing can't be turned off.");
			}

			this.inner.RenderBand(pageIndex, band, pixels);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
		}
	}
}
