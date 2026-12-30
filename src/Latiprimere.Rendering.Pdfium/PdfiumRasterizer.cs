using System.Globalization;
using System.Runtime.InteropServices;
using Latiprimere.Rendering.Pdfium.Interop;
using Latiprimere.Rendering.Pdfium.Resources;

namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Rasterises PDF documents with PDFium.
/// </summary>
/// <remarks>
/// <para>
/// PDFium is not thread-safe, so all PDFium work in the process is serialised: documents can be used from several
/// threads, but only one renders at a time.
/// </para>
/// <para>
/// PDFium parses each PDF in native code. For PDFs from anyone, limit what one can take with
/// <see cref="PdfiumOptions"/>: its size, how long a page may render for, and what the PDFs open at once may hold
/// together.
/// </para>
/// </remarks>
public sealed unsafe partial class PdfiumRasterizer : IPdfRasterizer, IPdfCombiner, IPdfComposer
{
	private const int InitialBufferBytes = 64 * 1024; // For streams whose length isn't known

	private readonly int maxDocumentBytes;       // The longest document opened
	private readonly PdfiumMemoryBudget? budget; // The most the open documents may hold together, or no limit
	private readonly TimeSpan renderTimeout;      // The longest a band may render for, or infinite

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfiumRasterizer"/> class with the default limits.
	/// </summary>
	public PdfiumRasterizer()
		: this(new PdfiumOptions())
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfiumRasterizer"/> class with the given limits.
	/// </summary>
	/// <param name="options">The limits; copied, so later changes have no effect.</param>
	/// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
	public PdfiumRasterizer(PdfiumOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		this.maxDocumentBytes = options.MaxDocumentBytes;
		this.budget = options.MaxOpenDocumentBytes is long limit ? new PdfiumMemoryBudget(limit) : null;
		this.renderTimeout = options.RenderTimeout;
	}

	/// <summary>
	/// Gets the budget for the memory the open documents hold, or <see langword="null"/> if there is no limit, for
	/// tests.
	/// </summary>
	internal PdfiumMemoryBudget? Budget
	{
		get
		{
			return this.budget;
		}
	}

	/// <inheritdoc/>
	/// <exception cref="PrintException">The document is longer than <see cref="PdfiumOptions.MaxDocumentBytes"/>,
	/// would take the documents open at once past <see cref="PdfiumOptions.MaxOpenDocumentBytes"/>, or PDFium can't
	/// open it.</exception>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		return PdfiumRasterizer.Open(content, this.maxDocumentBytes, options?.Password, this.renderTimeout, this.budget);
	}

	/// <summary>
	/// Opens a PDF document for rendering, refusing one longer than the given size.
	/// </summary>
	/// <param name="content">The PDF document, read from its current position.</param>
	/// <param name="maxDocumentBytes">The longest document accepted, in bytes.</param>
	/// <param name="password">The document's password, or <see langword="null"/>.</param>
	/// <param name="renderTimeout">The longest a band may render for, or <see langword="null"/> for the
	/// default.</param>
	/// <param name="budget">The budget to reserve the document's memory from, or <see langword="null"/> for no
	/// limit.</param>
	/// <returns>The open document. The caller disposes it.</returns>
	/// <exception cref="PrintException">The document is too large, would go past the budget, or PDFium can't open
	/// it.</exception>
	/// <remarks>Tests pass a small limit, as reaching the default isn't practical.</remarks>
	internal static IRasterDocument Open
	(
		Stream              content,
		int                 maxDocumentBytes,
		string?             password = null,
		TimeSpan?           renderTimeout = null,
		PdfiumMemoryBudget? budget = null
	)
	{
		ArgumentNullException.ThrowIfNull(content);

		// PDFium reads the document from memory until it is closed, so copy it somewhere that won't move. That is done
		// before taking the lock, so a slow stream doesn't hold up every other document's rendering
		(IntPtr data, int length, long reserved) = PdfiumRasterizer.CopyToNativeMemory(content, maxDocumentBytes, budget);

		try
		{
			lock (PdfiumLibrary.Lock)
			{
				PdfiumLibrary.EnsureInitialised();
				PdfiumLibrary.ReleasePending();
				IntPtr document = PdfiumNative.LoadMemDocument((byte*)data, (nuint)length, password);

				if (document == IntPtr.Zero)
				{
					throw PdfiumRasterizer.CreateLoadException(PdfiumNative.GetLastError(), password is not null);
				}

				return new PdfiumDocument(document, data, PdfiumNative.GetPageCount(document))
				{
					RenderTimeout = renderTimeout ?? PdfiumOptions.DefaultRenderTimeout,
					Budget        = budget,
					ReservedBytes = reserved
				};
			}
		}
		catch
		{
			// The document never took ownership of the bytes, or their reservation
			NativeMemory.Free((void*)data);
			budget?.Release(reserved);

			throw;
		}
	}

	/// <summary>
	/// Reads a stream to the end into newly allocated native memory.
	/// </summary>
	/// <param name="content">The stream.</param>
	/// <param name="maxDocumentBytes">The longest document accepted, in bytes.</param>
	/// <param name="budget">The budget to reserve the memory from, or <see langword="null"/> for no limit.</param>
	/// <returns>The memory, its length, and the bytes reserved from <paramref name="budget"/> for it. The caller must
	/// free it with <see cref="NativeMemory.Free(void*)"/>, then release the reservation.</returns>
	/// <exception cref="PrintException">The document is longer than <paramref name="maxDocumentBytes"/>, or the
	/// budget can't hold it.</exception>
	/// <remarks>
	/// <para>
	/// The data is read straight into native memory, so the document is held once, not also in a managed buffer.
	/// A seekable stream's remaining length sizes the buffer at once; otherwise it starts small and doubles.
	/// </para>
	/// <para>
	/// Each allocation is reserved from the budget first, so a document is refused before memory past the budget is
	/// taken. What is reserved is what is allocated, which for a stream of unknown length can be up to twice its data.
	/// </para>
	/// </remarks>
	private static (IntPtr Data, int Length, long Reserved) CopyToNativeMemory(Stream content, int maxDocumentBytes, PdfiumMemoryBudget? budget)
	{
		long expected = content.CanSeek ? Math.Max(0, content.Length - content.Position) : 0;

		if (expected > maxDocumentBytes)
		{
			throw PdfiumRasterizer.CreateTooLargeException(maxDocumentBytes);
		}

		// One byte more than a seekable stream's data, so reaching the end needs no second allocation
		nuint capacity = (nuint)Math.Max(expected + 1, PdfiumRasterizer.InitialBufferBytes);
		PdfiumRasterizer.Reserve(budget, (long)capacity);
		long reserved = (long)capacity;
		byte* data;

		try
		{
			data = (byte*)NativeMemory.Alloc(capacity);
		}
		catch
		{
			budget?.Release(reserved);

			throw;
		}

		long length = 0;

		try
		{
			while (true)
			{
				if ((nuint)length == capacity)
				{
					// Full at the limit is fine: growing to one byte past it shows whether more follows
					if (length > maxDocumentBytes)
					{
						throw PdfiumRasterizer.CreateTooLargeException(maxDocumentBytes);
					}

					// Realloc leaves the old block intact if it fails, so the catch below still frees it, and releases
					// the growth reserved for it with the rest
					nuint grown = (nuint)Math.Min((long)capacity * 2, maxDocumentBytes + 1L);
					PdfiumRasterizer.Reserve(budget, (long)(grown - capacity));
					reserved += (long)(grown - capacity);
					data = (byte*)NativeMemory.Realloc(data, grown);
					capacity = grown;
				}

				int chunk = (int)Math.Min((long)capacity - length, int.MaxValue);
				int read = content.Read(new Span<byte>(data + length, chunk));

				if (read == 0)
				{
					break;
				}

				length += read;
			}

			if (length > maxDocumentBytes)
			{
				throw PdfiumRasterizer.CreateTooLargeException(maxDocumentBytes);
			}

			return ((IntPtr)data, (int)length, reserved);
		}
		catch
		{
			NativeMemory.Free(data);
			budget?.Release(reserved);

			throw;
		}
	}

	/// <summary>
	/// Reserves bytes from a budget, if there is one.
	/// </summary>
	/// <param name="budget">The budget, or <see langword="null"/> for no limit.</param>
	/// <param name="bytes">The bytes about to be allocated.</param>
	/// <exception cref="PrintException">The budget can't hold them.</exception>
	private static void Reserve(PdfiumMemoryBudget? budget, long bytes)
	{
		if (budget is not null && !budget.TryReserve(bytes))
		{
			string limit = budget.Limit.ToString("N0", CultureInfo.CurrentCulture);

			throw new PrintException(ExceptionMessages.FormatPdfMemoryBudgetExceeded(limit));
		}
	}

	/// <summary>
	/// Creates the exception for a document too large to open from memory.
	/// </summary>
	/// <param name="maxDocumentBytes">The longest document accepted, in bytes.</param>
	/// <returns>The exception.</returns>
	private static PrintException CreateTooLargeException(int maxDocumentBytes)
	{
		string limit = maxDocumentBytes.ToString("N0", CultureInfo.CurrentCulture);

		return new PrintException(ExceptionMessages.FormatPdfTooLarge(limit));
	}

	/// <summary>
	/// Creates the exception for a document PDFium could not open.
	/// </summary>
	/// <param name="error">The FPDF_ERR_* code.</param>
	/// <param name="hasPassword">Whether a password was given, so a password error means it was wrong.</param>
	/// <returns>The exception, with the PDFium error as its native error code. It never holds the password.</returns>
	private static PrintException CreateLoadException(uint error, bool hasPassword)
	{
		string message = error switch
		{
			PdfiumConstants.ErrorPassword when hasPassword => ExceptionMessages.PdfPasswordWrong,
			PdfiumConstants.ErrorPassword                  => ExceptionMessages.PdfPasswordProtected,
			_                                              => ExceptionMessages.FormatPdfNotReadable(error),
		};

		return new PrintException(message) { NativeErrorCode = (int)error };
	}
}
