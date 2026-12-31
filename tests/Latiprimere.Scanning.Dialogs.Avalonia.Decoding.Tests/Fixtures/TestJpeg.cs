using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests.Fixtures;

/// <summary>
/// Makes JPEGs of coloured blocks, and reads the colours back. Each block is 32 pixels, so JPEG's own blur stays at its edges.
/// </summary>
internal static class TestJpeg
{
	/// <summary>How many pixels a block is, each way.</summary>
	internal const int Block = 32;

	/// <summary>What an EXIF segment made here also holds, as a scanner's might hold a small picture of the page.</summary>
	internal static ReadOnlySpan<byte> Secret
	{
		get
		{
			return "A small picture of the whole page"u8;
		}
	}

	/// <summary>The colours, by letter.</summary>
	private static readonly Dictionary<char, uint> Colors = new Dictionary<char, uint>
	{
		['r'] = 0xFFE02020,
		['g'] = 0xFF20C020,
		['b'] = 0xFF2020E0,
		['w'] = 0xFFFFFFFF,
		['k'] = 0xFF000000,
		['-'] = 0xFF808080
	};

	/// <summary>
	/// Makes a JPEG.
	/// </summary>
	/// <param name="blocks">Its blocks, by letter, with a slash between rows, such as "rg/bw".</param>
	/// <param name="orientation">How EXIF says it is stored, or <see langword="null"/> for no EXIF.</param>
	/// <param name="dpi">The resolution it says it has, across and down, as stored.</param>
	/// <returns>The file.</returns>
	internal static byte[] Create(string blocks, int? orientation = null, (double X, double Y)? dpi = null)
	{
		string[] rows = blocks.Split('/');
		PixelSize size = new PixelSize(rows[0].Length * TestJpeg.Block, rows.Length * TestJpeg.Block);
		int[] pixels = Enumerable.Range(0, size.Width * size.Height)
			.Select(place => (int)TestJpeg.Colors[rows[place / size.Width / TestJpeg.Block][place % size.Width / TestJpeg.Block]])
			.ToArray();

		using WriteableBitmap bitmap = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

		using (ILockedFramebuffer buffer = bitmap.Lock())
		{
			for (int y = 0; y < size.Height; y++)
			{
				Marshal.Copy(pixels, y * size.Width, buffer.Address + (y * buffer.RowBytes), size.Width);
			}
		}

		using MemoryStream file = new MemoryStream();
		bitmap.Save(file, new JpegBitmapEncoderOptions { Quality = 95 });
		byte[] jpeg = JpegDensity.Set(file.ToArray(), dpi?.X ?? 96, dpi?.Y ?? 96);

		if (orientation is null)
		{
			return jpeg;
		}

		// TIFF, big-endian: one entry, the orientation, and no more; then what a reader passes over
		byte[] exif = [.. "Exif\0\0MM\0*"u8, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, 0, 0, 0, 0, .. TestJpeg.Secret];

		return [0xFF, 0xD8, 0xFF, 0xE1, 0, (byte)(exif.Length + 2), .. exif, .. jpeg[2..]];
	}

	/// <summary>
	/// Makes a square white JPEG with thin lines down it.
	/// </summary>
	/// <param name="size">How wide and high it is, in pixels.</param>
	/// <param name="every">How many pixels there are from one line, of one pixel, to the next.</param>
	/// <param name="shade">Their shade.</param>
	/// <returns>The file.</returns>
	internal static byte[] CreateLines(int size, int every, byte shade)
	{
		int[] row = Enumerable.Range(0, size).Select(x => x % every == 0 ? unchecked((int)(0xFF000000 | (uint)(shade * 0x010101))) : -1).ToArray();
		using WriteableBitmap bitmap = new WriteableBitmap(new PixelSize(size, size), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

		using (ILockedFramebuffer buffer = bitmap.Lock())
		{
			for (int y = 0; y < size; y++)
			{
				Marshal.Copy(row, 0, buffer.Address + (y * buffer.RowBytes), size);
			}
		}

		using MemoryStream file = new MemoryStream();
		bitmap.Save(file, new JpegBitmapEncoderOptions { Quality = 100 });

		return file.ToArray();
	}

	/// <summary>
	/// Finds how light a picture is in its middle half, on average.
	/// </summary>
	/// <param name="picture">The picture.</param>
	/// <returns>The shade, from 0 for black to 255.</returns>
	internal static double FindShade(Bitmap picture)
	{
		PixelSize size = picture.PixelSize;
		using WriteableBitmap copy = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
		using ILockedFramebuffer buffer = copy.Lock();
		picture.CopyPixels(buffer);
		byte[] row = new byte[size.Width * sizeof(uint)];
		double sum = 0;

		for (int y = size.Height / 4; y < size.Height * 3 / 4; y++)
		{
			Marshal.Copy(buffer.Address + (y * buffer.RowBytes), row, 0, row.Length);
			sum += Enumerable.Range(size.Width / 4, size.Width / 2).Average(x => row[x * sizeof(uint)]);
		}

		return sum / (size.Height / 2);
	}

	/// <summary>
	/// Reads a JPEG's blocks, whichever way it says it is stored.
	/// </summary>
	/// <param name="jpeg">The file.</param>
	/// <returns>The nearest colour in the middle of each block, as <see cref="Create"/> takes them.</returns>
	internal static string Read(byte[] jpeg)
	{
		(int width, int height, int[] pixels) = TestJpeg.Decode(jpeg);

		return string.Join('/', Enumerable.Range(0, height / TestJpeg.Block).Select(y => string.Concat
		(
			Enumerable.Range(0, width / TestJpeg.Block)
				.Select(x => TestJpeg.FindNearest((uint)pixels[(((y * TestJpeg.Block) + (TestJpeg.Block / 2)) * width) + (x * TestJpeg.Block) + (TestJpeg.Block / 2)]))
		)));
	}

	/// <summary>
	/// Reads a JPEG's pixels.
	/// </summary>
	/// <param name="jpeg">The file.</param>
	/// <returns>Its size, and its pixels: opacity, red, green and blue.</returns>
	internal static (int Width, int Height, int[] Pixels) Decode(byte[] jpeg)
	{
		using MemoryStream file = new MemoryStream(jpeg);
		using WriteableBitmap bitmap = WriteableBitmap.Decode(file);
		(int width, int height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
		int[] pixels = new int[width * height];
		GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);

		try
		{
			bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), handle.AddrOfPinnedObject(), pixels.Length * sizeof(int), width * sizeof(int));
		}
		finally
		{
			handle.Free();
		}

		// Which colour comes first differs per platform
		return bitmap.Format == PixelFormat.Rgba8888
			? (width, height, [.. pixels.Select(pixel => (pixel & unchecked((int)0xFF00FF00)) | ((pixel >> 16) & 0xFF) | ((pixel & 0xFF) << 16))])
			: (width, height, pixels);
	}

	/// <summary>
	/// Finds the colour nearest to a pixel's.
	/// </summary>
	/// <param name="pixel">The pixel.</param>
	/// <returns>Its letter.</returns>
	private static char FindNearest(uint pixel)
	{
		return TestJpeg.Colors.MinBy(color => Enumerable.Range(0, 3).Sum(index => Math.Abs((int)((pixel >> (index * 8)) & 255) - (int)((color.Value >> (index * 8)) & 255)))).Key;
	}
}
