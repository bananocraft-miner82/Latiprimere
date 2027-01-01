namespace Latiprimere;

/// <summary>
/// Makes a smaller picture of a page with its shades changed, a row at a time, for a preview (ADR 0103, D6).
/// </summary>
/// <remarks>
/// Each shade is changed before the pixels are blended into fewer. The other way round, thin grey print would first be
/// blended with the white around it, and could then vanish while it is there on the page itself. A pixel is as
/// <see cref="AdjustedPage"/> has it. It is safe to make several rows at the same time.
/// </remarks>
internal sealed class ShrunkPage
{
	/// <summary>How many bits a colour takes.</summary>
	private const int ColorBits = 8;

	/// <summary>The bits that make a pixel opaque.</summary>
	private const uint Opaque = 0xFF00_0000;

	/// <summary>How wide the page is.</summary>
	private readonly int pageWidth;

	/// <summary>How high it is.</summary>
	private readonly int pageHeight;

	/// <summary>What each shade becomes, or <see langword="null"/> if none changes.</summary>
	private readonly byte[]? tones;

	/// <summary>
	/// Initialises a new instance of the <see cref="ShrunkPage"/> class.
	/// </summary>
	/// <param name="pageWidth">How wide the page is, in pixels.</param>
	/// <param name="pageHeight">How high it is.</param>
	/// <param name="width">How wide to make it, which is no wider.</param>
	/// <param name="height">How high to make it, likewise.</param>
	/// <param name="adjustments">What is done to it, of which only the brightness and contrast are used.</param>
	/// <exception cref="ArgumentOutOfRangeException">A size isn't more than 0, or it would become larger.</exception>
	public ShrunkPage(int pageWidth, int pageHeight, int width, int height, PageAdjustments adjustments)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		ArgumentOutOfRangeException.ThrowIfLessThan(pageWidth, width);
		ArgumentOutOfRangeException.ThrowIfLessThan(pageHeight, height);
		ArgumentNullException.ThrowIfNull(adjustments);

		this.pageWidth = pageWidth;
		this.pageHeight = pageHeight;
		this.Width = width;
		this.Height = height;
		this.tones = ToneCurve.Create(adjustments.Brightness, adjustments.Contrast);
	}

	/// <summary>Gets how wide the picture is, in pixels.</summary>
	public int Width { get; }

	/// <summary>Gets how high it is.</summary>
	public int Height { get; }

	/// <summary>
	/// Makes a row.
	/// </summary>
	/// <param name="y">Which, from 0 at the top.</param>
	/// <param name="page">The page's pixels.</param>
	/// <param name="stride">How many there are from one row of those to the next.</param>
	/// <param name="row">Takes the row, and has room for <see cref="Width"/> pixels or more.</param>
	/// <exception cref="ArgumentOutOfRangeException">There is no such row, or a span is too short.</exception>
	public void FillRow(int y, ReadOnlySpan<uint> page, int stride, Span<uint> row)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(y);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, this.Height);
		ArgumentOutOfRangeException.ThrowIfLessThan(stride, this.pageWidth);
		ArgumentOutOfRangeException.ThrowIfLessThan(page.Length, ((long)stride * (this.pageHeight - 1)) + this.pageWidth, nameof(page));
		ArgumentOutOfRangeException.ThrowIfLessThan(row.Length, this.Width, nameof(row));

		int top = ShrunkPage.Start(y, this.Height, this.pageHeight);
		int bottom = ShrunkPage.Start(y + 1, this.Height, this.pageHeight);

		for (int x = 0; x < this.Width; x++)
		{
			int left = ShrunkPage.Start(x, this.Width, this.pageWidth);
			int width = ShrunkPage.Start(x + 1, this.Width, this.pageWidth) - left;
			long low = 0;
			long middle = 0;
			long high = 0;

			for (int from = top; from < bottom; from++)
			{
				foreach (uint pixel in page.Slice((from * stride) + left, width))
				{
					low += this.Tone((byte)pixel);
					middle += this.Tone((byte)(pixel >> ShrunkPage.ColorBits));
					high += this.Tone((byte)(pixel >> (2 * ShrunkPage.ColorBits)));
				}
			}

			long count = (long)width * (bottom - top);
			row[x] = ShrunkPage.Opaque
				| (average(high) << (2 * ShrunkPage.ColorBits))
				| (average(middle) << ShrunkPage.ColorBits)
				| average(low);

			uint average(long sum)
			{
				return (uint)((sum + (count / 2)) / count);
			}
		}
	}

	/// <summary>
	/// Finds where the pixels start that one in the picture is made of. Each of the page's is in exactly one.
	/// </summary>
	/// <param name="place">The place in the picture.</param>
	/// <param name="size">The picture's size that way.</param>
	/// <param name="pageSize">The page's size that way.</param>
	/// <returns>The place on the page.</returns>
	private static int Start(int place, int size, int pageSize)
	{
		return (int)((long)place * pageSize / size);
	}

	/// <summary>
	/// Changes a shade.
	/// </summary>
	/// <param name="shade">The shade.</param>
	/// <returns>What it becomes.</returns>
	private byte Tone(byte shade)
	{
		return this.tones is null ? shade : this.tones[shade];
	}
}
