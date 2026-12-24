using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Latiprimere.Rendering.Pdfium.Interop;
using Latiprimere.Rendering.Pdfium.Resources;

namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Combining PDFs into one, so several documents print as one job (ADR 0087).
/// </summary>
public sealed unsafe partial class PdfiumRasterizer
{
	/// <inheritdoc/>
	/// <remarks>
	/// Every PDF is opened first, within <see cref="PdfiumOptions.MaxDocumentBytes"/> each and
	/// <see cref="PdfiumOptions.MaxOpenDocumentBytes"/> together, so a PDF that can't be read fails before anything is
	/// written. The combined PDF is put together in memory, then copied to <paramref name="destination"/>, so a slow
	/// stream doesn't hold up other documents' rendering. A password-protected PDF's pages are written without its
	/// password.
	/// </remarks>
	public int Combine(IReadOnlyList<PrintContent> documents, Stream destination, PdfCombineOptions? options = null)
	{
		PdfiumRasterizer.CheckCombine(documents, destination);
		options ??= PdfCombineOptions.Default;

		List<PdfiumDocument> opened = new List<PdfiumDocument>(documents.Count);

		try
		{
			foreach (PrintContent document in documents)
			{
				opened.Add((PdfiumDocument)this.Open(document.Content, new PdfOpenOptions { Password = document.Password }));
			}

			using MemoryStream combined = new MemoryStream();
			int pages = PdfiumRasterizer.WriteCombined(opened, options.PageMultiple, combined);

			combined.Position = 0;
			combined.CopyTo(destination);

			return pages;
		}
		finally
		{
			foreach (PdfiumDocument document in opened)
			{
				document.Dispose();
			}
		}
	}

	/// <summary>
	/// Checks what <see cref="Combine"/> is given, before anything is read.
	/// </summary>
	/// <param name="documents">The PDFs.</param>
	/// <param name="destination">Where the combined PDF goes.</param>
	private static void CheckCombine(IReadOnlyList<PrintContent> documents, Stream destination)
	{
		ArgumentNullException.ThrowIfNull(documents);
		ArgumentNullException.ThrowIfNull(destination);

		if (documents.Count == 0)
		{
			throw new ArgumentException(ExceptionMessages.CombineDocumentsEmpty, nameof(documents));
		}

		for (int index = 0; index < documents.Count; index++)
		{
			PrintContent? document = documents[index];

			if (document is null)
			{
				throw new ArgumentException(ExceptionMessages.FormatCombineDocumentNull(index + 1), nameof(documents));
			}

			if (document.Format != DocumentFormat.Pdf)
			{
				throw new ArgumentException(ExceptionMessages.FormatPdfCombineNotPdf(index + 1, document.Format), nameof(documents));
			}
		}

		if (!destination.CanWrite)
		{
			throw new ArgumentException(ExceptionMessages.CombineDestinationNotWritable, nameof(destination));
		}
	}

	/// <summary>
	/// Imports every page of the opened PDFs into a new document, with blank pages after each but the last to make its
	/// pages a multiple of <paramref name="pageMultiple"/>, and writes it out.
	/// </summary>
	/// <param name="opened">The PDFs, opened.</param>
	/// <param name="pageMultiple">The multiple each but the last is made up to.</param>
	/// <param name="combined">Where the result is written.</param>
	/// <returns>The number of pages written.</returns>
	private static int WriteCombined(List<PdfiumDocument> opened, int pageMultiple, MemoryStream combined)
	{
		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.EnsureInitialised();
			PdfiumLibrary.ReleasePending();

			IntPtr target = PdfiumNative.CreateNewDocument();

			if (target == IntPtr.Zero)
			{
				throw PdfiumRasterizer.CreateCombineException(ExceptionMessages.PdfCombineStepCreate);
			}

			try
			{
				int pages = 0;

				for (int index = 0; index < opened.Count; index++)
				{
					PdfiumDocument source = opened[index];

					if (PdfiumNative.ImportPages(target, source.Handle, null, pages) == 0)
					{
						throw PdfiumRasterizer.CreateCombineException(ExceptionMessages.FormatPdfCombineStepImport(index + 1));
					}

					pages += source.PageCount;

					if (index < opened.Count - 1 && source.PageCount > 0)
					{
						pages = PdfiumRasterizer.AddBlankPages(target, source, pages, pageMultiple, index);
					}
				}

				PdfiumRasterizer.Save(target, combined);

				return pages;
			}
			finally
			{
				PdfiumNative.CloseDocument(target);
			}
		}
	}

	/// <summary>
	/// Adds blank pages the size of a document's last page, until the pages so far are a multiple.
	/// </summary>
	/// <param name="target">The combined document.</param>
	/// <param name="source">The document just imported.</param>
	/// <param name="pages">The pages so far.</param>
	/// <param name="pageMultiple">The multiple.</param>
	/// <param name="index">The document's index, for a message.</param>
	/// <returns>The pages so far, blank ones included.</returns>
	private static int AddBlankPages(IntPtr target, PdfiumDocument source, int pages, int pageMultiple, int index)
	{
		int blanks = (pageMultiple - (source.PageCount % pageMultiple)) % pageMultiple;

		if (blanks == 0)
		{
			return pages;
		}

		PageSize size = source.GetPageSize(source.PageCount - 1);

		for (int blank = 0; blank < blanks; blank++)
		{
			IntPtr page = PdfiumNative.NewPage(target, pages, size.WidthPoints, size.HeightPoints);

			if (page == IntPtr.Zero)
			{
				throw PdfiumRasterizer.CreateCombineException(ExceptionMessages.FormatPdfCombineStepBlank(index + 1));
			}

			PdfiumNative.ClosePage(page);
			pages++;
		}

		return pages;
	}

	/// <summary>
	/// Writes a document out as a new file.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="combined">Where it is written.</param>
	private static void Save(IntPtr document, MemoryStream combined)
	{
		GCHandle state = GCHandle.Alloc(combined);

		try
		{
			PdfiumFileWrite fileWrite = new PdfiumFileWrite
			{
				Version    = 1,
				WriteBlock = &PdfiumRasterizer.WriteBlock,
				State      = GCHandle.ToIntPtr(state)
			};

			if (PdfiumNative.SaveAsCopy(document, &fileWrite, new CULong(0)) == 0)
			{
				throw PdfiumRasterizer.CreateCombineException(ExceptionMessages.PdfCombineStepSave);
			}
		}
		finally
		{
			state.Free();
		}
	}

	/// <summary>
	/// PDFium's callback for each block of the document it writes. A memory stream only fails for want of memory, which
	/// can't be thrown through PDFium, so it gives zero and the save fails.
	/// </summary>
	/// <param name="fileWrite">The struct given to <see cref="PdfiumNative.SaveAsCopy"/>.</param>
	/// <param name="data">The block.</param>
	/// <param name="size">Its length.</param>
	/// <returns>1 once written, 0 if it couldn't be.</returns>
	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
	private static int WriteBlock(PdfiumFileWrite* fileWrite, void* data, CULong size)
	{
		try
		{
			MemoryStream combined = (MemoryStream)GCHandle.FromIntPtr(fileWrite->State).Target!;
			combined.Write(new ReadOnlySpan<byte>(data, checked((int)size.Value)));

			return 1;
		}
		catch (Exception exception) when (exception is OutOfMemoryException or IOException or OverflowException or NotSupportedException)
		{
			return 0;
		}
	}

	/// <summary>
	/// Creates the exception for a step of combining that PDFium couldn't do.
	/// </summary>
	/// <param name="step">What failed.</param>
	/// <returns>The exception.</returns>
	private static PrintException CreateCombineException(string step)
	{
		return new PrintException(ExceptionMessages.FormatPdfCombineFailed(step));
	}
}
