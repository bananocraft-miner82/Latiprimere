using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Latiprimere.Rendering.Pdfium.Tests.Builders;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Rendering.Pdfium.Tests;

/// <summary>
/// Tests <see cref="IPdfPageDrawer.DrawPage"/>, which draws a page onto a Windows device context as GDI calls (ADR
/// 0071). Drawing goes to a device context over a bitmap in memory, so the pixels can be read; nothing is printed.
/// </summary>
public sealed partial class PdfiumPageDrawingTests
{
	/// <summary>Width of an A4 page at 72 DPI (one pixel per point).</summary>
	private const int PageWidth = 595;

	/// <summary>Height of an A4 page at 72 DPI.</summary>
	private const int PageHeight = 842;

	[Fact]
	public void GivenOpenedPdfWhenOpenedThenItCanDrawPages()
	{
		// Arrange, act
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();

		// Assert
		Assert.IsAssignableFrom<IPdfPageDrawer>(document);
	}

	[Fact]
	[SupportedOSPlatform("windows")]
	public void GivenMemoryDeviceContextWhenPageDrawnThenItsContentIsInPlace()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "Pages are drawn onto device contexts only on Windows.");
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();
		using MemoryCanvas canvas = new MemoryCanvas(PdfiumPageDrawingTests.PageWidth, PdfiumPageDrawingTests.PageHeight);

		// Act
		((IPdfPageDrawer)document).DrawPage(0, canvas.DeviceContext, 0, 0, PdfiumPageDrawingTests.PageWidth, PdfiumPageDrawingTests.PageHeight, RasterRotation.None, grayscale: false);

		// Assert — as PdfiumDocumentTests finds when the page is rendered to pixels: the corner white, the blue
		// rectangle (x 72-222, y 462-542 from the top) RGB(51,102,204), the rule (x 72-523, y 592) black to its end
		Assert.Equal((255, 255, 255), canvas.ReadPixel(5, 5));
		(int red, int green, int blue) = canvas.ReadPixel(150, 500);
		Assert.InRange(red, 45, 57);
		Assert.InRange(green, 96, 108);
		Assert.InRange(blue, 198, 210);
		Assert.Equal((0, 0, 0), canvas.ReadPixel(515, 592));
		Assert.Equal((255, 255, 255), canvas.ReadPixel(535, 592));
	}

	[Fact]
	[SupportedOSPlatform("windows")]
	public void GivenHalfTurnWhenPageDrawnThenItsContentIsUpsideDown()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "Pages are drawn onto device contexts only on Windows.");
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();
		using MemoryCanvas canvas = new MemoryCanvas(PdfiumPageDrawingTests.PageWidth, PdfiumPageDrawingTests.PageHeight);

		// Act
		((IPdfPageDrawer)document).DrawPage(0, canvas.DeviceContext, 0, 0, PdfiumPageDrawingTests.PageWidth, PdfiumPageDrawingTests.PageHeight, RasterRotation.Half, grayscale: false);

		// Assert — the blue rectangle's point, turned about the page's centre
		(int red, int green, int blue) = canvas.ReadPixel(PdfiumPageDrawingTests.PageWidth - 1 - 150, PdfiumPageDrawingTests.PageHeight - 1 - 500);
		Assert.InRange(red, 45, 57);
		Assert.InRange(green, 96, 108);
		Assert.InRange(blue, 198, 210);
		Assert.Equal((255, 255, 255), canvas.ReadPixel(150, 500));
	}

	[Fact]
	[SupportedOSPlatform("windows")]
	public void GivenGrayscaleWhenPageDrawnThenItsColourIsGrey()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "Pages are drawn onto device contexts only on Windows.");
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();
		using MemoryCanvas canvas = new MemoryCanvas(PdfiumPageDrawingTests.PageWidth, PdfiumPageDrawingTests.PageHeight);

		// Act
		((IPdfPageDrawer)document).DrawPage(0, canvas.DeviceContext, 0, 0, PdfiumPageDrawingTests.PageWidth, PdfiumPageDrawingTests.PageHeight, RasterRotation.None, grayscale: true);

		// Assert — the blue rectangle comes out a mid grey; the rule stays black
		(int red, int green, int blue) = canvas.ReadPixel(150, 500);
		Assert.InRange(red, 40, 215);
		Assert.InRange(Math.Abs(red - green), 0, 3);
		Assert.InRange(Math.Abs(red - blue), 0, 3);
		Assert.Equal((0, 0, 0), canvas.ReadPixel(515, 592));
	}

	[Fact]
	[SupportedOSPlatform("windows")]
	public void GivenAFilledInFormWhenPageDrawnThenItsFieldsAreOnIt()
	{
		// Arrange
		Assert.SkipUnless(OperatingSystem.IsWindows(), "Pages are drawn onto device contexts only on Windows.");
		using IRasterDocument document = new PdfiumRasterizer().Open(new MemoryStream(FormPdf.Create(hasLayer: true)));
		using MemoryCanvas canvas = new MemoryCanvas(400, 300);

		// Act
		((IPdfPageDrawer)document).DrawPage(0, canvas.DeviceContext, 0, 0, 400, 300, RasterRotation.None, grayscale: false);

		// Assert
		Assert.Equal((0, 0, 255), canvas.ReadPixel(FormPdf.Field.X, FormPdf.Field.Y));
		Assert.Equal((0, 0, 255), canvas.ReadPixel(FormPdf.TickedBox.X, FormPdf.TickedBox.Y));
		Assert.InRange(FormPdf.CountText(canvas.ReadPixel), 500, 5000);
		Assert.All([FormPdf.HiddenField, FormPdf.ScreenOnlyField, FormPdf.LayeredField], place => Assert.Equal((255, 255, 255), canvas.ReadPixel(place.X, place.Y)));
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(1)]
	public void GivenPageIndexOutOfRangeWhenDrawPageThenThrowsArgumentOutOfRangeException(int pageIndex)
	{
		// Arrange
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();

		// Act
		Action draw = () => ((IPdfPageDrawer)document).DrawPage(pageIndex, 1, 0, 0, 10, 10, RasterRotation.None, grayscale: false);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(draw);
	}

	[Theory]
	[InlineData(0, 10)]
	[InlineData(10, 0)]
	public void GivenEmptyRectangleWhenDrawPageThenThrowsArgumentOutOfRangeException(int width, int height)
	{
		// Arrange
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();

		// Act
		Action draw = () => ((IPdfPageDrawer)document).DrawPage(0, 1, 0, 0, width, height, RasterRotation.None, grayscale: false);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(draw);
	}

	[Fact]
	public void GivenRotationThisVersionDoesNotKnowWhenDrawPageThenThrowsArgumentOutOfRangeException()
	{
		// Arrange
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();

		// Act
		Action draw = () => ((IPdfPageDrawer)document).DrawPage(0, 1, 0, 0, 10, 10, (RasterRotation)4, grayscale: false);

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(draw);
		Assert.Equal("rotation", exception.ParamName);
	}

	[Fact]
	public void GivenNoDeviceContextWhenDrawPageThenThrowsArgumentException()
	{
		// Arrange
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();

		// Act
		Action draw = () => ((IPdfPageDrawer)document).DrawPage(0, 0, 0, 0, 10, 10, RasterRotation.None, grayscale: false);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(draw);
		Assert.Equal("deviceContext", exception.ParamName);
	}

	[Fact]
	public void GivenDisposedDocumentWhenDrawPageThenThrowsObjectDisposedException()
	{
		// Arrange
		IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();
		document.Dispose();

		// Act
		Action draw = () => ((IPdfPageDrawer)document).DrawPage(0, 1, 0, 0, 10, 10, RasterRotation.None, grayscale: false);

		// Assert
		Assert.Throws<ObjectDisposedException>(draw);
	}

	[Fact]
	public void GivenNotWindowsWhenDrawPageThenThrowsPlatformNotSupportedException()
	{
		// Arrange
		Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows draws pages.");
		using IRasterDocument document = PdfiumPageDrawingTests.OpenOnePage();

		// Act
		Action draw = () => ((IPdfPageDrawer)document).DrawPage(0, 1, 0, 0, 10, 10, RasterRotation.None, grayscale: false);

		// Assert
		Assert.Throws<PlatformNotSupportedException>(draw);
	}

	/// <summary>
	/// Opens the one-page mixed-content test PDF.
	/// </summary>
	/// <returns>The opened document.</returns>
	private static IRasterDocument OpenOnePage()
	{
		using FileStream content = TestDocuments.Open(TestDocuments.MixedOnePage);

		return new PdfiumRasterizer().Open(content);
	}

	/// <summary>
	/// A device context over a white 32-bit bitmap in memory, top-down, whose pixels can be read.
	/// </summary>
	[SupportedOSPlatform("windows")]
	private sealed partial class MemoryCanvas : IDisposable
	{
		private const uint Whiteness = 0x00FF0062; // PatBlt's raster operation that fills with white

		private readonly IntPtr bitmap;   // The DIB section
		private readonly IntPtr previous; // The bitmap the device context held before
		private readonly IntPtr bits;     // The DIB section's pixels, B, G, R, unused, rows top to bottom
		private readonly int width;       // Width in pixels

		/// <summary>
		/// Initialises a new instance of the <see cref="MemoryCanvas"/> class.
		/// </summary>
		/// <param name="width">Width in pixels.</param>
		/// <param name="height">Height in pixels.</param>
		public MemoryCanvas(int width, int height)
		{
			this.width = width;
			this.DeviceContext = MemoryCanvas.CreateCompatibleDC(IntPtr.Zero);

			BitmapInfoHeader header = new BitmapInfoHeader
			{
				Size = Marshal.SizeOf<BitmapInfoHeader>(),
				Width = width,
				Height = -height,
				Planes = 1,
				BitCount = 32,
			};

			this.bitmap = MemoryCanvas.CreateDIBSection(this.DeviceContext, in header, 0, out this.bits, IntPtr.Zero, 0);
			this.previous = MemoryCanvas.SelectObject(this.DeviceContext, this.bitmap);
			MemoryCanvas.PatBlt(this.DeviceContext, 0, 0, width, height, MemoryCanvas.Whiteness);
		}

		/// <summary>
		/// Gets the device context.
		/// </summary>
		public IntPtr DeviceContext { get; }

		/// <summary>
		/// Reads one pixel.
		/// </summary>
		/// <param name="x">The column.</param>
		/// <param name="y">The row, from the top.</param>
		/// <returns>The red, green and blue values.</returns>
		public (int Red, int Green, int Blue) ReadPixel(int x, int y)
		{
			MemoryCanvas.GdiFlush();
			int pixel = Marshal.ReadInt32(this.bits, ((y * this.width) + x) * 4);

			return ((pixel >> 16) & 0xFF, (pixel >> 8) & 0xFF, pixel & 0xFF);
		}

		/// <summary>
		/// Frees the bitmap and the device context.
		/// </summary>
		public void Dispose()
		{
			MemoryCanvas.SelectObject(this.DeviceContext, this.previous);
			MemoryCanvas.DeleteObject(this.bitmap);
			MemoryCanvas.DeleteDC(this.DeviceContext);
		}

		/// <summary>CreateCompatibleDC.</summary>
		/// <param name="deviceContext">A device context to match, or zero for the screen.</param>
		/// <returns>The new device context.</returns>
		[LibraryImport("gdi32")]
		private static partial IntPtr CreateCompatibleDC(IntPtr deviceContext);

		/// <summary>CreateDIBSection.</summary>
		/// <param name="deviceContext">The device context.</param>
		/// <param name="header">The bitmap's header.</param>
		/// <param name="usage">DIB_RGB_COLORS.</param>
		/// <param name="bits">Receives the pixels' address.</param>
		/// <param name="section">No file mapping.</param>
		/// <param name="offset">Zero.</param>
		/// <returns>The bitmap.</returns>
		[LibraryImport("gdi32")]
		private static partial IntPtr CreateDIBSection(IntPtr deviceContext, in BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

		/// <summary>SelectObject.</summary>
		/// <param name="deviceContext">The device context.</param>
		/// <param name="gdiObject">The object to select.</param>
		/// <returns>The object it replaces.</returns>
		[LibraryImport("gdi32")]
		private static partial IntPtr SelectObject(IntPtr deviceContext, IntPtr gdiObject);

		/// <summary>PatBlt.</summary>
		/// <param name="deviceContext">The device context.</param>
		/// <param name="x">The left.</param>
		/// <param name="y">The top.</param>
		/// <param name="width">The width.</param>
		/// <param name="height">The height.</param>
		/// <param name="operation">The raster operation.</param>
		/// <returns>Whether it succeeded.</returns>
		[LibraryImport("gdi32")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static partial bool PatBlt(IntPtr deviceContext, int x, int y, int width, int height, uint operation);

		/// <summary>GdiFlush: finishes the drawing batched so far.</summary>
		/// <returns>Whether it succeeded.</returns>
		[LibraryImport("gdi32")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static partial bool GdiFlush();

		/// <summary>DeleteObject.</summary>
		/// <param name="gdiObject">The object.</param>
		/// <returns>Whether it succeeded.</returns>
		[LibraryImport("gdi32")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static partial bool DeleteObject(IntPtr gdiObject);

		/// <summary>DeleteDC.</summary>
		/// <param name="deviceContext">The device context.</param>
		/// <returns>Whether it succeeded.</returns>
		[LibraryImport("gdi32")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static partial bool DeleteDC(IntPtr deviceContext);

		/// <summary>
		/// BITMAPINFOHEADER, for an uncompressed bitmap with no colour table.
		/// </summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct BitmapInfoHeader
		{
			public int Size;
			public int Width;
			public int Height;
			public short Planes;
			public short BitCount;
			public int Compression;
			public int SizeImage;
			public int XPelsPerMeter;
			public int YPelsPerMeter;
			public int ClrUsed;
			public int ClrImportant;
		}
	}
}
