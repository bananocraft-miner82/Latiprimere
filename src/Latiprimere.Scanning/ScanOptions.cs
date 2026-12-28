namespace Latiprimere.Scanning;

/// <summary>
/// How to scan. What is left at its default is chosen to suit the scanner, so <see cref="Default"/> works on any that
/// makes JPEGs.
/// </summary>
/// <remarks>
/// Anything asked for that the scanner can't do is refused with <see cref="NotSupportedException"/> before it starts,
/// never replaced with something near it.
/// </remarks>
public sealed record ScanOptions
{
	/// <summary>
	/// The resolution chosen when none is asked for, in dots per inch, or the nearest the scanner has: enough to print
	/// the page again or read its text.
	/// </summary>
	public static readonly int PreferredResolution = 300;

	/// <summary>
	/// The default of <see cref="MaxDocumentBytes"/>: 256 MiB.
	/// </summary>
	public static readonly long DefaultMaxDocumentBytes = 256L * 1024 * 1024;

	private readonly ScanSource source = ScanSource.Automatic;          // Backs Source
	private readonly ScanColorMode colorMode = ScanColorMode.Automatic; // Backs ColorMode
	private readonly ScanFormat format = ScanFormat.Jpeg;               // Backs Format
	private readonly int? resolution;                                   // Backs Resolution
	private readonly long maxDocumentBytes = ScanOptions.DefaultMaxDocumentBytes; // Backs MaxDocumentBytes

	/// <summary>
	/// Gets the default options: the feeder if there is paper in it, otherwise the glass; one side; colour, if the
	/// scanner has it; about 300 dpi; and JPEG.
	/// </summary>
	public static ScanOptions Default { get; } = new ScanOptions();

	/// <summary>
	/// Gets where to scan from.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">Set to a value the enum doesn't define.</exception>
	public ScanSource Source
	{
		get
		{
			return this.source;
		}

		init
		{
			ArgumentOutOfRangeException.ThrowIfUndefined(value, nameof(this.Source));
			this.source = value;
		}
	}

	/// <summary>
	/// Gets a value indicating whether to scan both sides of each sheet, which takes a feeder that can.
	/// </summary>
	public bool Duplex { get; init; }

	/// <summary>
	/// Gets the colours to scan in.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">Set to a value the enum doesn't define.</exception>
	public ScanColorMode ColorMode
	{
		get
		{
			return this.colorMode;
		}

		init
		{
			ArgumentOutOfRangeException.ThrowIfUndefined(value, nameof(this.ColorMode));

			this.colorMode = value;
		}
	}

	/// <summary>
	/// Gets the resolution in dots per inch, the same across the page and down it; or <see langword="null"/> for
	/// <see cref="PreferredResolution"/>, or the nearest the scanner has.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">Set to less than 1.</exception>
	public int? Resolution
	{
		get
		{
			return this.resolution;
		}

		init
		{
			if (value is not null)
			{
				ArgumentOutOfRangeException.ThrowIfLessThan(value.Value, 1, nameof(this.Resolution));
			}

			this.resolution = value;
		}
	}

	/// <summary>
	/// Gets the format to have the scan in.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">Set to a value the enum doesn't define.</exception>
	public ScanFormat Format
	{
		get
		{
			return this.format;
		}

		init
		{
			ArgumentOutOfRangeException.ThrowIfUndefined(value, nameof(this.Format));

			this.format = value;
		}
	}

	/// <summary>
	/// Gets the size of the paper, to scan only that much, from the corner sheets are aligned with; or
	/// <see langword="null"/> for everything the scanner can see.
	/// </summary>
	/// <remarks>
	/// Give it for the feeder where you can: without it, some scanners make every page as long as the longest sheet the
	/// feeder takes, with the rest blank. Its width goes across the scanner. For a sheet lying sideways, turn it with <see cref="MediaSize.Custom"/>, such
	/// as <c>MediaSize.Custom(210, 148)</c> for A5.
	/// </remarks>
	public MediaSize? MediaSize { get; init; }

	/// <summary>
	/// Gets the most bytes read for one document, so a scanner that never stops sending can't fill a disk. Reading more
	/// fails with <see cref="ScanException"/>.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">Set to less than 1.</exception>
	public long MaxDocumentBytes
	{
		get
		{
			return this.maxDocumentBytes;
		}

		init
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(this.MaxDocumentBytes));

			this.maxDocumentBytes = value;
		}
	}
}
