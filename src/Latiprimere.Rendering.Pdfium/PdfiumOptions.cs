namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Limits on the PDFs <see cref="PdfiumRasterizer"/> opens and renders, for applications that print PDFs from
/// anyone, such as a web application's users.
/// </summary>
public sealed class PdfiumOptions
{
	/// <summary>
	/// The default longest PDF opened: 536,870,912 bytes, 512 MiB. That is room for large scans and drawings, while
	/// bounding what one PDF can take; up to <see cref="int.MaxValue"/> bytes, about 2 GB, can be allowed.
	/// </summary>
	public static readonly int DefaultMaxDocumentBytes = 512 * 1024 * 1024;

	/// <summary>
	/// The default longest a band of a page may take to render: 2 minutes.
	/// </summary>
	public static readonly TimeSpan DefaultRenderTimeout = TimeSpan.FromMinutes(2);

	/// <summary>
	/// The longest render timeout accepted: far more than any page needs, and no risk of overflowing a deadline.
	/// </summary>
	private static readonly TimeSpan MaxRenderTimeout = TimeSpan.FromDays(365);

	private int maxDocumentBytes = PdfiumOptions.DefaultMaxDocumentBytes; // Backs MaxDocumentBytes
	private long? maxOpenDocumentBytes = null;                            // Backs MaxOpenDocumentBytes
	private TimeSpan renderTimeout = PdfiumOptions.DefaultRenderTimeout;  // Backs RenderTimeout

	/// <summary>
	/// Gets or sets the longest PDF opened, in bytes, up to <see cref="int.MaxValue"/>. Defaults to
	/// <see cref="DefaultMaxDocumentBytes"/>, 512 MiB.
	/// </summary>
	/// <remarks>
	/// The whole PDF is held in memory while it is open, so a lower limit bounds what one document can take. A longer
	/// one is refused with a <see cref="PrintException"/> before more than the limit is read, and before PDFium sees
	/// any of it. To bound what several documents open at once take together, set
	/// <see cref="MaxOpenDocumentBytes"/> too.
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
	public int MaxDocumentBytes
	{
		get
		{
			return this.maxDocumentBytes;
		}
		set
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
			this.maxDocumentBytes = value;
		}
	}

	/// <summary>
	/// Gets or sets the most memory, in bytes, that the PDFs open at once from one rasteriser may hold together, or
	/// <see langword="null"/> for no limit. Defaults to <see langword="null"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each open PDF holds its whole content in memory until it is disposed, which for a print job is when the job has
	/// been sent. <see cref="MaxDocumentBytes"/> bounds one document; this bounds them all, for an application that
	/// prints several PDFs from anyone at the same time. A PDF that would take the total past the limit is refused
	/// with a <see cref="PrintException"/> as it is read, before PDFium sees any of it, rather than waiting, so a web
	/// application can answer at once and the request can be tried again.
	/// </para>
	/// <para>
	/// The limit belongs to the rasteriser made from these options. <c>AddLatiprimerePdfium</c> registers one for the
	/// whole application.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
	public long? MaxOpenDocumentBytes
	{
		get
		{
			return this.maxOpenDocumentBytes;
		}
		set
		{
			if (value is not null)
			{
				ArgumentOutOfRangeException.ThrowIfLessThan(value.Value, 1L, nameof(value));
			}

			this.maxOpenDocumentBytes = value;
		}
	}

	/// <summary>
	/// Gets or sets the longest a band of a page may take to render, or <see cref="Timeout.InfiniteTimeSpan"/> for no
	/// limit. Defaults to <see cref="DefaultRenderTimeout"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A PDF can be made to keep a renderer busy for as long as its author likes, and only one PDF renders at a time
	/// in a process, as PDFium isn't thread-safe; so without a limit, one such PDF would hold up every other. When the
	/// limit runs out, the band is abandoned with a <see cref="PrintException"/>, and the next rendering can start.
	/// </para>
	/// <para>
	/// PDFium checks the time between the steps of drawing a page, so a single step that takes long, such as decoding
	/// one huge image, can overrun it. Reading a page's content, when it is first rendered, isn't counted.
	/// </para>
	/// </remarks>
	/// <exception cref="ArgumentOutOfRangeException">The value is not positive, other than
	/// <see cref="Timeout.InfiniteTimeSpan"/>, or is longer than a year.</exception>
	public TimeSpan RenderTimeout
	{
		get
		{
			return this.renderTimeout;
		}
		set
		{
			if (value != Timeout.InfiniteTimeSpan)
			{
				ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
				ArgumentOutOfRangeException.ThrowIfGreaterThan(value, PdfiumOptions.MaxRenderTimeout);
			}

			this.renderTimeout = value;
		}
	}
}
