namespace Latiprimere;

/// <summary>
/// Makes the pixels of a page that is adjusted, a row at a time, from those that were scanned: upright, straightened, cropped
/// and then brightened (ADR 0103, D4).
/// </summary>
/// <remarks>
/// Every new pixel is taken straight from the scanned ones, so a page that is both on its side and crooked is only blurred
/// once, and what is cut off is never made. A pixel is 32 bits, with its opacity in the highest 8; the order of its colours
/// doesn't matter, as each is treated alike. It is safe to make several rows at the same time.
/// </remarks>
internal sealed class AdjustedPage
{
	/// <summary>White, and opaque: what comes in where there was no page.</summary>
	private const uint White = 0xFFFF_FFFF;

	/// <summary>The bits that make a pixel opaque.</summary>
	private const uint Opaque = 0xFF00_0000;

	/// <summary>How many bits a colour takes.</summary>
	private const int ColorBits = 8;

	/// <summary>How many bits a pixel's three colours take.</summary>
	private const int ColorsBits = 3 * ColorBits;

	/// <summary>How many pixels each way a new one is blended from.</summary>
	private const int Taps = 4;

	/// <summary>How many places between two pixels are told apart.</summary>
	private const int Places = 256;

	/// <summary>How many bits a weight has behind the point. Two are multiplied with a colour, which has to fit in 32.</summary>
	private const int WeightBits = 10;

	/// <summary>How much each of the <see cref="Taps"/> pixels counts, for each of the <see cref="Places"/>.</summary>
	private static readonly int[] Weights = AdjustedPage.MakeWeights();

	/// <summary>How wide the scanned page is, as stored.</summary>
	private readonly int storedWidth;

	/// <summary>How high it is.</summary>
	private readonly int storedHeight;

	/// <summary>Where the first new pixel comes from, and how far that moves with each pixel to the right, and each down.</summary>
	private readonly (double X, double Y) origin, right, down;

	/// <summary>Whether it is turned by other than quarters, so new pixels lie between scanned ones.</summary>
	private readonly bool isBlended;

	/// <summary>What each shade becomes, or <see langword="null"/> if none changes.</summary>
	private readonly byte[]? tones;

	/// <summary>
	/// Initialises a new instance of the <see cref="AdjustedPage"/> class.
	/// </summary>
	/// <param name="storedWidth">How wide the scanned page is, as stored.</param>
	/// <param name="storedHeight">How high it is.</param>
	/// <param name="orientation">How it is stored, as EXIF numbers it.</param>
	/// <param name="dpi">Its resolution, across and down, once upright.</param>
	/// <param name="frame">What is left of it, in pixels of the upright page.</param>
	/// <param name="adjustments">What is done to it.</param>
	private AdjustedPage
	(
		int                                        storedWidth,
		int                                        storedHeight,
		int                                        orientation,
		(double X, double Y)                       dpi,
		(int Left, int Top, int Width, int Height) frame,
		PageAdjustments                            adjustments
	)
	{
		this.storedWidth = storedWidth;
		this.storedHeight = storedHeight;
		this.Width = frame.Width;
		this.Height = frame.Height;
		this.DpiX = dpi.X;
		this.DpiY = dpi.Y;
		this.isBlended = adjustments.Angle != 0;
		this.tones = ToneCurve.Create(adjustments.Brightness, adjustments.Contrast);

		// Back from where a pixel ends up to where it was: to turn it back is to turn it the other way. Pixels that aren't
		// square are turned as they lie on the paper, or the page would be skewed
		(double sine, double cosine) = Math.SinCos(adjustments.Angle * Math.PI / 180);
		double shape = dpi.X / dpi.Y;
		(int xx, int xy, int yx, int yy) = ImageOrientation.Turn(orientation);

		(double X, double Y) toStored(double x, double y)
		{
			(double u, double v) = ((cosine * x) + (sine * shape * y), (cosine * y) - (sine / shape * x));

			// A turn by quarters is undone by its transpose
			return ((xx * u) + (xy * v), (yx * u) + (yy * v));
		}

		this.right = toStored(1, 0);
		this.down = toStored(0, 1);

		// Around the middle of the whole page, between the middles of pixels
		(int width, int height) = AdjustedPage.Upright(storedWidth, storedHeight, orientation);
		(double startX, double startY) = toStored(frame.Left + 0.5 - (width / 2.0), frame.Top + 0.5 - (height / 2.0));
		this.origin = (startX + (storedWidth / 2.0) - 0.5, startY + (storedHeight / 2.0) - 0.5);
	}

	/// <summary>Gets how wide it is, in pixels.</summary>
	public int Width { get; }

	/// <summary>Gets how high it is.</summary>
	public int Height { get; }

	/// <summary>Gets its resolution across, in dots per inch.</summary>
	public double DpiX { get; }

	/// <summary>Gets its resolution down.</summary>
	public double DpiY { get; }

	/// <summary>
	/// Works out a page. For a preview, give a smaller picture of the scanned page and its resolution.
	/// </summary>
	/// <param name="storedWidth">How wide the scanned page is, as stored.</param>
	/// <param name="storedHeight">How high it is.</param>
	/// <param name="orientation">How it is stored, as EXIF numbers it: 1 is upright.</param>
	/// <param name="dpiX">Its resolution across, as stored.</param>
	/// <param name="dpiY">Its resolution down.</param>
	/// <param name="adjustments">What is done to it.</param>
	/// <returns>The page, or <see langword="null"/> if nothing would be left of it.</returns>
	/// <exception cref="ArgumentOutOfRangeException">A size or resolution isn't more than 0.</exception>
	public static AdjustedPage? Create(int storedWidth, int storedHeight, int orientation, double dpiX, double dpiY, PageAdjustments adjustments)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedWidth);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(storedHeight);
		ArgumentOutOfRangeException.ThrowIfNotPositive(dpiX);
		ArgumentOutOfRangeException.ThrowIfNotPositive(dpiY);
		ArgumentNullException.ThrowIfNull(adjustments);

		(int width, int height) = AdjustedPage.Upright(storedWidth, storedHeight, orientation);
		(double X, double Y) dpi = AdjustedPage.Upright(dpiX, dpiY, orientation);
		PageCrop crop = adjustments.Crop;
		int left = AdjustedPage.ToPixels(crop.Left, dpi.X, width);
		int top = AdjustedPage.ToPixels(crop.Top, dpi.Y, height);
		int keptWidth = width - left - AdjustedPage.ToPixels(crop.Right, dpi.X, width);
		int keptHeight = height - top - AdjustedPage.ToPixels(crop.Bottom, dpi.Y, height);

		return keptWidth > 0 && keptHeight > 0
			? new AdjustedPage(storedWidth, storedHeight, orientation, dpi, (left, top, keptWidth, keptHeight), adjustments)
			: null;
	}

	/// <summary>
	/// Makes a row.
	/// </summary>
	/// <param name="y">Which, from 0 at the top.</param>
	/// <param name="stored">The scanned page's pixels, as stored.</param>
	/// <param name="stride">How many there are from one row of those to the next.</param>
	/// <param name="row">Takes the row, and has room for <see cref="Width"/> pixels or more.</param>
	/// <exception cref="ArgumentOutOfRangeException">There is no such row, or a span is too short.</exception>
	public void FillRow(int y, ReadOnlySpan<uint> stored, int stride, Span<uint> row)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(y);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, this.Height);
		ArgumentOutOfRangeException.ThrowIfLessThan(stride, this.storedWidth);
		ArgumentOutOfRangeException.ThrowIfLessThan(stored.Length, ((long)stride * (this.storedHeight - 1)) + this.storedWidth, nameof(stored));
		ArgumentOutOfRangeException.ThrowIfLessThan(row.Length, this.Width, nameof(row));

		row = row[..this.Width];
		double startX = this.origin.X + (y * this.down.X);
		double startY = this.origin.Y + (y * this.down.Y);

		if (this.isBlended)
		{
			for (int x = 0; x < row.Length; x++)
			{
				row[x] = this.Blend(stored, stride, startX + (x * this.right.X), startY + (x * this.right.Y));
			}
		}
		else
		{
			// Each comes from exactly one, and the next from the one beside it, whichever side that is
			int from = ((int)Math.Round(startY) * stride) + (int)Math.Round(startX);
			int step = ((int)this.right.Y * stride) + (int)this.right.X;

			for (int x = 0; x < row.Length; x++, from += step)
			{
				row[x] = stored[from] | AdjustedPage.Opaque;
			}
		}

		if (this.tones is not null)
		{
			AdjustedPage.Tone(row, this.tones);
		}
	}

	/// <summary>
	/// Gives a size across and down as it is once a page is upright.
	/// </summary>
	/// <typeparam name="T">The kind of number.</typeparam>
	/// <param name="x">Across, as stored.</param>
	/// <param name="y">Down, as stored.</param>
	/// <param name="orientation">How it is stored.</param>
	/// <returns>The two, the other way round if it is stored on its side.</returns>
	private static (T X, T Y) Upright<T>(T x, T y, int orientation)
	{
		return ImageOrientation.IsSideways(orientation) ? (y, x) : (x, y);
	}

	/// <summary>
	/// Gives a length in pixels.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <param name="dpi">The resolution.</param>
	/// <param name="most">The most it can be.</param>
	/// <returns>The pixels.</returns>
	private static int ToPixels(double millimetres, double dpi, int most)
	{
		return (int)Math.Min(Math.Round(Units.MillimetresToDots(millimetres, dpi)), most);
	}

	/// <summary>
	/// Works out how much each pixel counts, by the curve of Catmull and Rom: it keeps small print sharper than blending the
	/// nearest two each way does.
	/// </summary>
	/// <returns>The weights, <see cref="Taps"/> for each place, which add up to one.</returns>
	private static int[] MakeWeights()
	{
		const int one = 1 << AdjustedPage.WeightBits;
		int[] weights = new int[AdjustedPage.Places * AdjustedPage.Taps];

		for (int place = 0; place < AdjustedPage.Places; place++)
		{
			double t = (double)place / AdjustedPage.Places;
			int before = (int)Math.Round(one * ((((-0.5 * t) + 1) * t) - 0.5) * t);
			int second = (int)Math.Round(one * (((((-1.5 * t) + 2) * t) + 0.5) * t));
			int after = (int)Math.Round(one * ((0.5 * t) - 0.5) * t * t);
			int at = place * AdjustedPage.Taps;

			// The first takes what rounding leaves, so white stays white
			(weights[at], weights[at + 1], weights[at + 2], weights[at + 3]) = (before, one - before - second - after, second, after);
		}

		return weights;
	}

	/// <summary>
	/// Changes a row's shades.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="tones">What each becomes.</param>
	private static void Tone(Span<uint> row, byte[] tones)
	{
		for (int x = 0; x < row.Length; x++)
		{
			uint pixel = row[x];
			row[x] = AdjustedPage.Opaque
				| ((uint)tones[(byte)(pixel >> (2 * AdjustedPage.ColorBits))] << (2 * AdjustedPage.ColorBits))
				| ((uint)tones[(byte)(pixel >> AdjustedPage.ColorBits)] << AdjustedPage.ColorBits)
				| tones[(byte)pixel];
		}
	}

	/// <summary>
	/// Makes a pixel from those around a place between them.
	/// </summary>
	/// <param name="stored">The scanned pixels.</param>
	/// <param name="stride">How many there are from one row to the next.</param>
	/// <param name="x">The place across, where 0 is the middle of the first pixel.</param>
	/// <param name="y">The place down.</param>
	/// <returns>The pixel.</returns>
	private uint Blend(ReadOnlySpan<uint> stored, int stride, double x, double y)
	{
		// In places between pixels, then the first of the pixels each way
		int placeX = (int)Math.Floor((x * AdjustedPage.Places) + 0.5);
		int placeY = (int)Math.Floor((y * AdjustedPage.Places) + 0.5);
		int firstX = (placeX >> AdjustedPage.ColorBits) - 1;
		int firstY = (placeY >> AdjustedPage.ColorBits) - 1;

		if (firstX <= -AdjustedPage.Taps || firstY <= -AdjustedPage.Taps || firstX >= this.storedWidth || firstY >= this.storedHeight)
		{
			return AdjustedPage.White;
		}

		ReadOnlySpan<int> across = AdjustedPage.Weights.AsSpan((placeX & (AdjustedPage.Places - 1)) * AdjustedPage.Taps, AdjustedPage.Taps);
		ReadOnlySpan<int> down = AdjustedPage.Weights.AsSpan((placeY & (AdjustedPage.Places - 1)) * AdjustedPage.Taps, AdjustedPage.Taps);
		int low = 0;
		int middle = 0;
		int high = 0;

		for (int tapY = 0; tapY < AdjustedPage.Taps; tapY++)
		{
			bool isOnPage = (uint)(firstY + tapY) < (uint)this.storedHeight;
			int from = isOnPage ? (firstY + tapY) * stride : 0;

			for (int tapX = 0; tapX < AdjustedPage.Taps; tapX++)
			{
				uint pixel = isOnPage && (uint)(firstX + tapX) < (uint)this.storedWidth ? stored[from + firstX + tapX] : AdjustedPage.White;
				int weight = down[tapY] * across[tapX];
				low += weight * (byte)pixel;
				middle += weight * (byte)(pixel >> AdjustedPage.ColorBits);
				high += weight * (byte)(pixel >> (2 * AdjustedPage.ColorBits));
			}
		}

		return AdjustedPage.Opaque
			| (AdjustedPage.ToColor(high) << (2 * AdjustedPage.ColorBits))
			| (AdjustedPage.ToColor(middle) << AdjustedPage.ColorBits)
			| AdjustedPage.ToColor(low);
	}

	/// <summary>
	/// Rounds a blended colour, which can go a little past black or white beside an edge.
	/// </summary>
	/// <param name="sum">The colour, with two weights' bits behind the point.</param>
	/// <returns>The colour, from 0 to 255.</returns>
	private static uint ToColor(int sum)
	{
		return (uint)Math.Clamp((sum + (1 << ((2 * AdjustedPage.WeightBits) - 1))) >> (2 * AdjustedPage.WeightBits), 0, byte.MaxValue);
	}
}
