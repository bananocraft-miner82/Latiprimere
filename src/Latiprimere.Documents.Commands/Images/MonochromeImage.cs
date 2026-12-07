using Latiprimere.Documents.Commands.Resources;
using Latiprimere.Ipp.Documents;

namespace Latiprimere.Documents.Commands;

/// <summary>
/// A picture of black and white dots, as label and receipt printers print images: rows of 1-bit pixels, packed eight
/// to a byte from the most significant bit, with black as 1 (ADR 0072).
/// </summary>
/// <remarks>
/// Make one from a PNG with <see cref="FromPng"/>, from grey pixels with <see cref="FromGray"/>, or from rows already
/// packed with <see cref="FromPackedRows"/>, then place it with <see cref="ZplLabel.Image"/> or
/// <see cref="EscPosReceipt.Image"/>. A printer prints one dot for each pixel, so size it in dots at the printer's
/// resolution, with <see cref="MonochromeImageOptions.WidthDots"/> and <see cref="MonochromeImageOptions.HeightDots"/>.
/// </remarks>
public sealed class MonochromeImage
{
	/// <summary>The most pixels an image may have, before or after scaling: 64 million, 64 MB of grey.</summary>
	internal const long MaxPixels = 64_000_000;

	/// <summary>The largest PNG file read, in bytes.</summary>
	internal const int MaxPngBytes = 64 * 1024 * 1024;

	/// <summary>The side of the ordered dither matrix.</summary>
	private const int DitherSize = 8;

	/// <summary>
	/// An 8×8 Bayer matrix, as Latiprimere's raster printing uses: each cell's place, 0 to 63, in the order pixels turn
	/// black as grey darkens.
	/// </summary>
	private static readonly byte[] DitherOrder =
	[
		0, 32, 8, 40, 2, 34, 10, 42,
		48, 16, 56, 24, 50, 18, 58, 26,
		12, 44, 4, 36, 14, 46, 6, 38,
		60, 28, 52, 20, 62, 30, 54, 22,
		3, 35, 11, 43, 1, 33, 9, 41,
		51, 19, 59, 27, 49, 17, 57, 25,
		15, 47, 7, 39, 13, 45, 5, 37,
		63, 31, 55, 23, 61, 29, 53, 21,
	];

	private readonly byte[] rows; // Packed rows, top to bottom, each BytesPerRow long

	/// <summary>
	/// Initialises a new instance of the <see cref="MonochromeImage"/> class.
	/// </summary>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="rows">The packed rows, which the image keeps.</param>
	private MonochromeImage(int width, int height, byte[] rows)
	{
		this.Width = width;
		this.Height = height;
		this.rows = rows;
	}

	/// <summary>
	/// Gets the width in pixels: the dots across.
	/// </summary>
	public int Width { get; }

	/// <summary>
	/// Gets the height in pixels: the dots down.
	/// </summary>
	public int Height { get; }

	/// <summary>
	/// Gets the bytes in each packed row: the width divided by eight, rounded up.
	/// </summary>
	public int BytesPerRow
	{
		get
		{
			return MonochromeImage.GetBytesPerRow(this.Width);
		}
	}

	/// <summary>
	/// Gets every packed row, top to bottom.
	/// </summary>
	internal ReadOnlySpan<byte> Rows
	{
		get
		{
			return this.rows;
		}
	}

	/// <summary>
	/// Makes an image from rows already packed: eight pixels a byte, the most significant bit first, black as 1, each
	/// row padded to a whole byte.
	/// </summary>
	/// <param name="rows">The rows, top to bottom; at least <c>height</c> rows of <c>(width + 7) / 8</c> bytes.</param>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <returns>The image, with its own copy of the rows.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> is less
	/// than 1, or the image would have more than 64 million pixels.</exception>
	/// <exception cref="ArgumentException"><paramref name="rows"/> is too short.</exception>
	public static MonochromeImage FromPackedRows(ReadOnlySpan<byte> rows, int width, int height)
	{
		MonochromeImage.CheckSize(width, height);

		int bytesPerRow = MonochromeImage.GetBytesPerRow(width);
		long needed = (long)bytesPerRow * height;

		if (rows.Length < needed)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageDataTooShort(rows.Length, needed), nameof(rows));
		}

		byte[] copy = rows[..(int)needed].ToArray();
		int spareBits = (bytesPerRow * 8) - width;

		if (spareBits > 0)
		{
			// The padding past the last pixel is white, whatever was given, so no stray dots print
			byte mask = (byte)(0xFF << spareBits);

			for (int y = 0; y < height; y++)
			{
				copy[(y * bytesPerRow) + bytesPerRow - 1] &= mask;
			}
		}

		return new MonochromeImage(width, height, copy);
	}

	/// <summary>
	/// Makes an image from 8-bit grey pixels, 0 black to 255 white, scaled and turned into dots as the options say.
	/// </summary>
	/// <param name="pixels">The pixels, a byte each, rows top to bottom with no padding.</param>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="options">How to make the dots, and the size; <see langword="null"/> for
	/// <see cref="MonochromeImageOptions.Default"/>.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A size is less than 1, or the image would have more than 64
	/// million pixels.</exception>
	/// <exception cref="ArgumentException"><paramref name="pixels"/> holds fewer than <c>width × height</c>
	/// pixels.</exception>
	public static MonochromeImage FromGray(ReadOnlySpan<byte> pixels, int width, int height, MonochromeImageOptions? options = null)
	{
		MonochromeImage.CheckSize(width, height);

		long needed = (long)width * height;

		if (pixels.Length < needed)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageDataTooShort(pixels.Length, needed), nameof(pixels));
		}

		options ??= MonochromeImageOptions.Default;
		(int targetWidth, int targetHeight) = MonochromeImage.GetTargetSize(width, height, options);

		ReadOnlySpan<byte> gray = targetWidth == width && targetHeight == height
			? pixels[..(int)needed]
			: MonochromeImage.Resample(pixels, width, height, targetWidth, targetHeight);

		return MonochromeImage.ToDots(gray, targetWidth, targetHeight, options);
	}

	/// <summary>
	/// Makes an image from a PNG, of any colour type and bit depth, with transparency laid over white and turned as
	/// its EXIF orientation says, then scaled and turned into dots as the options say.
	/// </summary>
	/// <param name="content">The PNG, read from its current position to its end. The caller keeps it.</param>
	/// <param name="options">How to make the dots, and the size; <see langword="null"/> for
	/// <see cref="MonochromeImageOptions.Default"/>.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The file is larger than 64 MiB, or the image, or the size asked for, has
	/// more than 64 million pixels.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A size asked for is less than 1.</exception>
	/// <exception cref="PrintException">It isn't a PNG, or is damaged.</exception>
	public static MonochromeImage FromPng(Stream content, MonochromeImageOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(content);

		byte[] data = MonochromeImage.ReadAll(content);
		PngHeader png = PngReader.Read(data);

		if ((long)png.Width * png.Height > MonochromeImage.MaxPixels)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageTooManyPixels(png.Width, png.Height, MonochromeImage.MaxPixels), nameof(content));
		}

		byte[] gray = new byte[(long)png.Width * png.Height];
		int width = png.Width;

		PngRows.DecodeRows(png, (y, pixels) =>
		{
			Span<byte> row = gray.AsSpan(y * width, width);

			if (png.IsGrey)
			{
				pixels[..width].CopyTo(row);

				return;
			}

			for (int x = 0; x < width; x++)
			{
				// The weights Latiprimere's bi-level rendering uses for grey from colour
				row[x] = (byte)(((77 * pixels[x * 3]) + (150 * pixels[(x * 3) + 1]) + (29 * pixels[(x * 3) + 2]) + 128) >> 8);
			}
		});

		(byte[] upright, int uprightWidth, int uprightHeight) = MonochromeImage.TurnUpright(gray, png.Width, png.Height, png.Orientation);

		return MonochromeImage.FromGray(upright, uprightWidth, uprightHeight, options);
	}

	/// <summary>
	/// Gets one packed row.
	/// </summary>
	/// <param name="y">The row, from the top.</param>
	/// <returns>The row's <see cref="BytesPerRow"/> bytes.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="y"/> is outside the image.</exception>
	public ReadOnlySpan<byte> GetRow(int y)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(y);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, this.Height);

		return this.rows.AsSpan(y * this.BytesPerRow, this.BytesPerRow);
	}

	/// <summary>
	/// Tells whether a pixel is black: a dot the printer prints.
	/// </summary>
	/// <param name="x">The column, from the left.</param>
	/// <param name="y">The row, from the top.</param>
	/// <returns><see langword="true"/> for black.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The pixel is outside the image.</exception>
	public bool IsBlack(int x, int y)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(x);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, this.Width);

		return (this.GetRow(y)[x / 8] & (0x80 >> (x % 8))) != 0;
	}

	/// <summary>
	/// Gets the bytes in a packed row of the given width.
	/// </summary>
	/// <param name="width">The pixels across.</param>
	/// <returns>The bytes.</returns>
	private static int GetBytesPerRow(int width)
	{
		return (width + 7) / 8;
	}

	/// <summary>
	/// Checks a size is at least a pixel each way and no more than <see cref="MaxPixels"/> in all.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <exception cref="ArgumentOutOfRangeException">It isn't.</exception>
	private static void CheckSize(int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);

		if ((long)width * height > MonochromeImage.MaxPixels)
		{
			throw new ArgumentOutOfRangeException(nameof(width), ExceptionMessages.FormatImageTooManyPixels(width, height, MonochromeImage.MaxPixels));
		}
	}

	/// <summary>
	/// Works out the size to scale to: the image's own, the size asked for, or one side asked for and the other kept
	/// in proportion.
	/// </summary>
	/// <param name="width">The image's width.</param>
	/// <param name="height">The image's height.</param>
	/// <param name="options">The options.</param>
	/// <returns>The size.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A size asked for is less than 1, or too large.</exception>
	private static (int Width, int Height) GetTargetSize(int width, int height, MonochromeImageOptions options)
	{
		int targetWidth = options.WidthDots
			?? (options.HeightDots is int heightDots ? (int)Math.Max(1, Math.Round((double)width * heightDots / height)) : width);
		int targetHeight = options.HeightDots
			?? (options.WidthDots is int widthDots ? (int)Math.Max(1, Math.Round((double)height * widthDots / width)) : height);

		if (targetWidth < 1 || targetHeight < 1 || (long)targetWidth * targetHeight > MonochromeImage.MaxPixels)
		{
			throw new ArgumentOutOfRangeException(nameof(options), ExceptionMessages.FormatImageTooManyPixels(targetWidth, targetHeight, MonochromeImage.MaxPixels));
		}

		return (targetWidth, targetHeight);
	}

	/// <summary>
	/// Scales grey pixels to another size: each new pixel the average of the pixels it covers when shrinking, the
	/// nearest when enlarging.
	/// </summary>
	/// <param name="pixels">The pixels.</param>
	/// <param name="width">Their width.</param>
	/// <param name="height">Their height.</param>
	/// <param name="targetWidth">The new width.</param>
	/// <param name="targetHeight">The new height.</param>
	/// <returns>The scaled pixels.</returns>
	private static byte[] Resample(ReadOnlySpan<byte> pixels, int width, int height, int targetWidth, int targetHeight)
	{
		byte[] output = new byte[(long)targetWidth * targetHeight];

		for (int y = 0; y < targetHeight; y++)
		{
			int top = (int)((long)y * height / targetHeight);
			int bottom = Math.Max(top + 1, (int)((long)(y + 1) * height / targetHeight));

			for (int x = 0; x < targetWidth; x++)
			{
				int left = (int)((long)x * width / targetWidth);
				int right = Math.Max(left + 1, (int)((long)(x + 1) * width / targetWidth));
				long sum = 0;

				for (int sourceY = top; sourceY < bottom; sourceY++)
				{
					ReadOnlySpan<byte> row = pixels.Slice(sourceY * width, width);

					for (int sourceX = left; sourceX < right; sourceX++)
					{
						sum += row[sourceX];
					}
				}

				long count = (long)(bottom - top) * (right - left);
				output[((long)y * targetWidth) + x] = (byte)((sum + (count / 2)) / count);
			}
		}

		return output;
	}

	/// <summary>
	/// Turns grey pixels into packed dots, by threshold or dither.
	/// </summary>
	/// <param name="gray">The pixels.</param>
	/// <param name="width">Their width.</param>
	/// <param name="height">Their height.</param>
	/// <param name="options">How.</param>
	/// <returns>The image.</returns>
	private static MonochromeImage ToDots(ReadOnlySpan<byte> gray, int width, int height, MonochromeImageOptions options)
	{
		int bytesPerRow = MonochromeImage.GetBytesPerRow(width);
		byte[] rows = new byte[(long)bytesPerRow * height];
		bool dither = options.Conversion == MonochromeConversion.Dither;

		for (int y = 0; y < height; y++)
		{
			ReadOnlySpan<byte> line = gray.Slice(y * width, width);
			Span<byte> output = rows.AsSpan(y * bytesPerRow, bytesPerRow);
			int matrixRow = (y % MonochromeImage.DitherSize) * MonochromeImage.DitherSize;

			for (int x = 0; x < width; x++)
			{
				// Dithered as raster printing dithers: 0 is always ink, 255 never
				int threshold = dither
					? (MonochromeImage.DitherOrder[matrixRow + (x % MonochromeImage.DitherSize)] * 4) + 2
					: options.Threshold;

				if (line[x] < threshold)
				{
					output[x / 8] |= (byte)(0x80 >> (x % 8));
				}
			}
		}

		return new MonochromeImage(width, height, rows);
	}

	/// <summary>
	/// Turns grey pixels upright, as an EXIF orientation says they are stored: mirrored, turned, or both.
	/// </summary>
	/// <param name="gray">The pixels as stored.</param>
	/// <param name="width">Their width.</param>
	/// <param name="height">Their height.</param>
	/// <param name="orientation">The EXIF orientation, 1 to 8; 1, or anything else, is upright.</param>
	/// <returns>The upright pixels and their size.</returns>
	private static (byte[] Pixels, int Width, int Height) TurnUpright(byte[] gray, int width, int height, int orientation)
	{
		if (orientation is < 2 or > 8)
		{
			return (gray, width, height);
		}

		bool swaps = orientation >= 5;
		int outputWidth = swaps ? height : width;
		int outputHeight = swaps ? width : height;
		byte[] output = new byte[gray.Length];

		for (int y = 0; y < outputHeight; y++)
		{
			for (int x = 0; x < outputWidth; x++)
			{
				(int sourceX, int sourceY) = orientation switch
				{
					2 => (width - 1 - x, y),
					3 => (width - 1 - x, height - 1 - y),
					4 => (x, height - 1 - y),
					5 => (y, x),
					6 => (y, height - 1 - x),
					7 => (width - 1 - y, height - 1 - x),
					_ => (width - 1 - y, x),
				};

				output[((long)y * outputWidth) + x] = gray[((long)sourceY * width) + sourceX];
			}
		}

		return (output, outputWidth, outputHeight);
	}

	/// <summary>
	/// Reads a stream to its end, refusing one larger than <see cref="MaxPngBytes"/>.
	/// </summary>
	/// <param name="content">The stream.</param>
	/// <returns>Its bytes.</returns>
	/// <exception cref="ArgumentException">It is too large.</exception>
	private static byte[] ReadAll(Stream content)
	{
		using MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;

		while ((read = content.Read(buffer, 0, buffer.Length)) > 0)
		{
			if (copy.Length + read > MonochromeImage.MaxPngBytes)
			{
				throw new ArgumentException(ExceptionMessages.FormatImageFileTooLarge(MonochromeImage.MaxPngBytes / (1024 * 1024)), nameof(content));
			}

			copy.Write(buffer, 0, read);
		}

		return copy.ToArray();
	}
}
