using System.Buffers;
using System.Runtime.InteropServices;
using Latiprimere.Rendering.Pdfium.Interop;
using Latiprimere.Rendering.Pdfium.Resources;

namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Placing a PDF's pages on the pages of a new one (ADR 0098).
/// </summary>
/// <remarks>
/// <para>
/// The pages are placed with PDFium's own N-up, which writes what they share, such as a logo or a font, once. Its grid
/// is only a start: each page is then moved to where it belongs. Placing them one by one with
/// <c>FPDF_NewXObjectFromPage</c> writes what they share again for each page.
/// </para>
/// <para>
/// PDFium looks through the whole document each time it writes a page's content, so the sheets are made a group at a
/// time and joined, which also lets other documents render in between.
/// </para>
/// </remarks>
public sealed unsafe partial class PdfiumRasterizer
{
	private const int SheetsPerGroup = 100;        // Few enough to be quick; what pages share is written once a group
	private const int FlattenForPrinting = 1;      // FLAT_PRINT: what prints, rather than what shows on a screen
	private const float PlaceholderPoints = 10;    // A blank page's size, which is taken off its sheet again
	private const int CheckPixelsPerPoint = 2;     // Pages with layers are compared at 144 dpi
	private const int CheckMaxPixels = 2000;       // Or fewer, along the longer side of a large page
	private const int CheckRows = 256;             // Rows compared at a time
	private const int CheckTolerance = 8;          // How far a colour may differ, of 255

	/// <inheritdoc/>
	/// <remarks>
	/// The PDF is opened within <see cref="PdfiumOptions.MaxDocumentBytes"/> and
	/// <see cref="PdfiumOptions.MaxOpenDocumentBytes"/>. PDFium doesn't copy which layers are hidden, so each page of a PDF
	/// that may have a hidden one is rendered and compared, within <see cref="PdfiumOptions.RenderTimeout"/>, and one that
	/// would show something hidden is refused. The new PDF is put together in memory, then copied to
	/// <paramref name="destination"/>.
	/// </remarks>
	public void Compose
	(
		PrintContent            document,
		IReadOnlyList<PdfSheet> sheets,
		Stream                  destination,
		PdfComposeOptions?      options = null,
		CancellationToken       cancellationToken = default
	)
	{
		PdfiumRasterizer.CheckCompose(document, sheets, destination);
		cancellationToken.ThrowIfCancellationRequested();
		options ??= PdfComposeOptions.Default;

		using PdfiumDocument source = (PdfiumDocument)this.Open(document.Content, new PdfOpenOptions { Password = document.Password });
		PdfiumRasterizer.CheckProtection(source, document);
		PdfiumRasterizer.CheckPages(sheets, source.PageCount);
		int[] pages = [.. sheets.SelectMany(sheet => sheet.Placements).Select(placement => placement.PageIndex).Distinct().Order()];

		if (PdfiumRasterizer.MayHideLayers(source))
		{
			foreach (int page in pages)
			{
				cancellationToken.ThrowIfCancellationRequested();

				if (!this.LooksTheSameCopied(source, page))
				{
					throw new PrintException(ExceptionMessages.FormatPdfComposeHiddenLayer(page + 1));
				}
			}
		}

		foreach (int page in pages)
		{
			cancellationToken.ThrowIfCancellationRequested();
			this.Flatten(source, page);
		}

		using MemoryStream composed = new MemoryStream();
		PdfiumRasterizer.WriteSheets(source, sheets, options.IsGrayscale, composed, cancellationToken);
		composed.Position = 0;
		composed.CopyTo(destination);
	}

	/// <summary>
	/// Checks what <see cref="Compose"/> is given, before anything is read.
	/// </summary>
	/// <param name="document">The PDF.</param>
	/// <param name="sheets">The new pages.</param>
	/// <param name="destination">Where the new PDF goes.</param>
	private static void CheckCompose(PrintContent document, IReadOnlyList<PdfSheet> sheets, Stream destination)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(sheets);
		ArgumentNullException.ThrowIfNull(destination);

		if (document.Format != DocumentFormat.Pdf)
		{
			throw new ArgumentException(ExceptionMessages.FormatPdfComposeNotPdf(document.Format), nameof(document));
		}

		if (sheets.Count == 0)
		{
			throw new ArgumentException(ExceptionMessages.PdfComposeSheetsEmpty, nameof(sheets));
		}

		for (int index = 0; index < sheets.Count; index++)
		{
			PdfSheet sheet = sheets[index] ?? throw new ArgumentException(ExceptionMessages.FormatPdfComposeSheetNull(index + 1), nameof(sheets));

			if (!PdfiumRasterizer.IsLength(sheet.Size.WidthPoints) || !PdfiumRasterizer.IsLength(sheet.Size.HeightPoints) || !sheet.Placements.All(PdfiumRasterizer.IsValid))
			{
				throw new ArgumentException(ExceptionMessages.FormatPdfComposeSheetInvalid(index + 1), nameof(sheets));
			}
		}

		if (!destination.CanWrite)
		{
			throw new ArgumentException(ExceptionMessages.PdfComposeDestinationNotWritable, nameof(destination));
		}
	}

	/// <summary>
	/// Refuses a PDF that anyone can open but not change or copy from, as anyone could with the new one. Who gives its
	/// password has been told that the new one has none.
	/// </summary>
	/// <param name="source">The PDF.</param>
	/// <param name="document">What it was opened from.</param>
	private static void CheckProtection(PdfiumDocument source, PrintContent document)
	{
		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();

			if (document.Password is null && PdfiumNative.GetSecurityRevision(source.Handle) != PdfiumConstants.NotEncrypted)
			{
				throw new PrintException(ExceptionMessages.PdfComposeProtected);
			}
		}
	}

	/// <summary>
	/// Checks that the pages placed are the document's.
	/// </summary>
	/// <param name="sheets">The new pages.</param>
	/// <param name="pageCount">The document's pages.</param>
	private static void CheckPages(IReadOnlyList<PdfSheet> sheets, int pageCount)
	{
		for (int index = 0; index < sheets.Count; index++)
		{
			foreach (PdfPlacement placement in sheets[index].Placements)
			{
				if (placement.PageIndex < 0 || placement.PageIndex >= pageCount)
				{
					string message = ExceptionMessages.FormatPdfComposePageMissing(index + 1, placement.PageIndex + 1, pageCount);

					throw new ArgumentException(message, nameof(sheets));
				}
			}
		}
	}

	/// <summary>
	/// Says whether a placement is a rectangle.
	/// </summary>
	/// <param name="placement">The placement.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsValid(PdfPlacement placement)
	{
		return double.IsFinite(placement.X)
			&& double.IsFinite(placement.Y)
			&& PdfiumRasterizer.IsLength(placement.Width)
			&& PdfiumRasterizer.IsLength(placement.Height)
			&& placement.Rotation is >= RasterRotation.None and <= RasterRotation.Counterclockwise90;
	}

	/// <summary>
	/// Says whether a number is a length something can have.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsLength(double value)
	{
		return double.IsFinite(value) && value > 0;
	}

	/// <summary>
	/// Says whether a PDF may have a hidden layer. PDFium doesn't tell, but writes a document's dictionaries as plain text.
	/// A layer is hidden by a list of those that are, named OFF, or by something set to OFF. Many programs write the list
	/// though it is empty. The name could be there for another reason: the pages are then compared for nothing, which is
	/// slow for a long PDF. A rule that hides something while a layer shows is copied, so it needs no comparison.
	/// </summary>
	/// <param name="source">The PDF.</param>
	/// <returns>Whether it may have one.</returns>
	private static bool MayHideLayers(PdfiumDocument source)
	{
		using NameSearchStream search = new NameSearchStream("/OFF"u8, "/OFF[]"u8);

		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();

			// One that can't be written is treated as having one
			return !PdfiumRasterizer.TrySave(source.Handle, search) || search.IsFound;
		}
	}

	/// <summary>
	/// Makes every sheet and writes the new PDF.
	/// </summary>
	/// <param name="source">The PDF, its pages flattened.</param>
	/// <param name="sheets">The new pages.</param>
	/// <param name="isGrey">Whether they show in grey.</param>
	/// <param name="composed">Where the result is written.</param>
	/// <param name="cancellationToken">Cancels it, between groups and sheets.</param>
	private static void WriteSheets(PdfiumDocument source, IReadOnlyList<PdfSheet> sheets, bool isGrey, MemoryStream composed, CancellationToken cancellationToken)
	{
		IntPtr joined = IntPtr.Zero;

		try
		{
			for (int first = 0; first < sheets.Count; first += PdfiumRasterizer.SheetsPerGroup)
			{
				PdfSheet[] group = [.. sheets.Skip(first).Take(PdfiumRasterizer.SheetsPerGroup)];

				lock (PdfiumLibrary.Lock)
				{
					PdfiumLibrary.ReleasePending();
					IntPtr made = PdfiumRasterizer.MakeGroup(source, group, first, isGrey, cancellationToken);

					if (joined == IntPtr.Zero)
					{
						joined = made;
					}
					else
					{
						PdfiumRasterizer.Join(joined, made, first);
					}
				}
			}

			lock (PdfiumLibrary.Lock)
			{
				if (!PdfiumRasterizer.TrySave(joined, composed))
				{
					throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepSave);
				}
			}
		}
		finally
		{
			if (joined != IntPtr.Zero)
			{
				lock (PdfiumLibrary.Lock)
				{
					PdfiumNative.CloseDocument(joined);
				}
			}
		}
	}

	/// <summary>
	/// Adds a group of sheets to the ones before, and closes it. Call while holding the PDFium lock.
	/// </summary>
	/// <param name="joined">The sheets before.</param>
	/// <param name="made">The group.</param>
	/// <param name="count">How many sheets there are before it.</param>
	private static void Join(IntPtr joined, IntPtr made, int count)
	{
		try
		{
			if (PdfiumNative.ImportPages(joined, made, null, count) == 0)
			{
				throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepImport);
			}
		}
		finally
		{
			PdfiumNative.CloseDocument(made);
		}
	}

	/// <summary>
	/// Makes a document of some sheets. Call while holding the PDFium lock.
	/// </summary>
	/// <param name="source">The PDF whose pages are placed.</param>
	/// <param name="group">The sheets.</param>
	/// <param name="first">How many sheets come before them, for a message.</param>
	/// <param name="isGrey">Whether they show in grey.</param>
	/// <param name="cancellationToken">Cancels it, between sheets.</param>
	/// <returns>The document, which the caller closes.</returns>
	private static IntPtr MakeGroup(PdfiumDocument source, PdfSheet[] group, int first, bool isGrey, CancellationToken cancellationToken)
	{
		// At least two to a sheet: PDFium makes no form objects, which can be moved, of one
		int slots = Math.Max(2, group.Max(sheet => sheet.Placements.Count));
		IntPtr made = PdfiumRasterizer.PlaceInGrid(source, group, slots);

		try
		{
			for (int index = 0; index < group.Length; index++)
			{
				cancellationToken.ThrowIfCancellationRequested();
				IntPtr page = PdfiumRasterizer.LoadPage(made, index);

				try
				{
					if (!PdfiumRasterizer.TryArrange(source, page, group[index], slots, isGrey))
					{
						throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.FormatPdfComposeStepPlace(first + index + 1));
					}
				}
				finally
				{
					PdfiumNative.ClosePage(page);
				}
			}

			return made;
		}
		catch
		{
			PdfiumNative.CloseDocument(made);

			throw;
		}
	}

	/// <summary>
	/// Makes a document with a page for each sheet, holding its pages in a row, and blank ones to fill it up.
	/// </summary>
	/// <param name="source">The PDF whose pages are placed.</param>
	/// <param name="group">The sheets.</param>
	/// <param name="slots">The pages on each.</param>
	/// <returns>The document, which the caller closes.</returns>
	private static IntPtr PlaceInGrid(PdfiumDocument source, PdfSheet[] group, int slots)
	{
		IntPtr ordered = PdfiumNative.CreateNewDocument();

		if (ordered == IntPtr.Zero)
		{
			throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepCreate);
		}

		try
		{
			PdfiumRasterizer.Import(ordered, source, [.. group.SelectMany(sheet => sheet.Placements).Select(placement => placement.PageIndex)]);
			int position = 0;

			foreach (PdfSheet sheet in group)
			{
				position += sheet.Placements.Count;

				for (int blank = sheet.Placements.Count; blank < slots; blank++)
				{
					IntPtr page = PdfiumNative.NewPage(ordered, position, PdfiumRasterizer.PlaceholderPoints, PdfiumRasterizer.PlaceholderPoints);

					if (page == IntPtr.Zero)
					{
						throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepCreate);
					}

					PdfiumNative.ClosePage(page);
					position++;
				}
			}

			// The size is only for the grid: each sheet is given its own
			IntPtr placed = PdfiumNative.ImportPagesToOne(ordered, slots * PdfiumRasterizer.PlaceholderPoints, PdfiumRasterizer.PlaceholderPoints, (nuint)slots, 1);

			return placed != IntPtr.Zero ? placed : throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepImport);
		}
		finally
		{
			PdfiumNative.CloseDocument(ordered);
		}
	}

	/// <summary>
	/// Imports pages of a PDF into a new document.
	/// </summary>
	/// <param name="target">The new document, empty.</param>
	/// <param name="source">The PDF.</param>
	/// <param name="pages">The pages, in order; may repeat.</param>
	private static void Import(IntPtr target, PdfiumDocument source, int[] pages)
	{
		if (pages.Length == 0)
		{
			return;
		}

		fixed (int* first = pages)
		{
			if (PdfiumNative.ImportPagesByIndex(target, source.Handle, first, new CULong((uint)pages.Length), 0) == 0)
			{
				throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepImport);
			}
		}
	}

	/// <summary>
	/// Gives a sheet its size, and moves the pages on it to where they belong.
	/// </summary>
	/// <param name="source">The PDF the pages are from.</param>
	/// <param name="page">The sheet, with its pages in a row.</param>
	/// <param name="sheet">Where they belong.</param>
	/// <param name="slots">The pages on it, blank ones included.</param>
	/// <param name="isGrey">Whether it shows in grey.</param>
	/// <returns>Whether PDFium did all of it.</returns>
	private static bool TryArrange(PdfiumDocument source, IntPtr page, PdfSheet sheet, int slots, bool isGrey)
	{
		if (PdfiumNative.CountObjects(page) != slots)
		{
			return false;
		}

		for (int slot = slots - 1; slot >= sheet.Placements.Count; slot--)
		{
			IntPtr blank = PdfiumNative.GetObject(page, slot);

			if (PdfiumNative.RemoveObject(page, blank) == 0)
			{
				return false;
			}

			PdfiumNative.DestroyObject(blank);
		}

		for (int slot = 0; slot < sheet.Placements.Count; slot++)
		{
			PdfPlacement placement = sheet.Placements[slot];
			PdfiumMatrix matrix = PdfiumMatrix.Create(source.GetPageSize(placement.PageIndex), placement, sheet.Size.HeightPoints);

			if (PdfiumNative.SetObjectMatrix(PdfiumNative.GetObject(page, slot), &matrix) == 0)
			{
				return false;
			}
		}

		PdfiumNative.SetMediaBox(page, 0, 0, (float)sheet.Size.WidthPoints, (float)sheet.Size.HeightPoints);

		return (!isGrey || PdfiumRasterizer.TryTurnGrey(page, sheet.Size)) && PdfiumNative.GenerateContent(page) != 0;
	}

	/// <summary>
	/// Covers a sheet with white that takes only the colour out of what is under it, so text stays text.
	/// </summary>
	/// <param name="page">The sheet.</param>
	/// <param name="size">Its size.</param>
	/// <returns>Whether PDFium did it.</returns>
	private static bool TryTurnGrey(IntPtr page, PageSize size)
	{
		IntPtr cover = PdfiumNative.NewRectangle(0, 0, (float)size.WidthPoints, (float)size.HeightPoints);

		if (cover == IntPtr.Zero)
		{
			return false;
		}

		if (PdfiumNative.SetFillColor(cover, byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue) == 0 || PdfiumNative.SetDrawMode(cover, 1, 0) == 0)
		{
			PdfiumNative.DestroyObject(cover);

			return false;
		}

		PdfiumNative.SetBlendMode(cover, "Saturation");
		PdfiumNative.InsertObject(page, cover);

		return true;
	}

	/// <summary>
	/// Loads a page, which the caller closes. Call while holding the PDFium lock.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pageIndex">The page.</param>
	/// <returns>The page.</returns>
	private static IntPtr LoadPage(IntPtr document, int pageIndex)
	{
		IntPtr page = PdfiumNative.LoadPage(document, pageIndex);

		return page != IntPtr.Zero ? page : throw new PrintException(ExceptionMessages.FormatPageLoadFailed(pageIndex + 1));
	}

	/// <summary>
	/// Creates the exception for a step of composing that PDFium couldn't do.
	/// </summary>
	/// <param name="step">What failed.</param>
	/// <returns>The exception.</returns>
	private static PrintException CreateComposeException(string step)
	{
		return new PrintException(ExceptionMessages.FormatPdfComposeFailed(step));
	}

	/// <summary>
	/// Makes a page's annotations and form fields part of it, as only a page's content is placed.
	/// </summary>
	/// <param name="source">The PDF.</param>
	/// <param name="pageIndex">The page.</param>
	private void Flatten(PdfiumDocument source, int pageIndex)
	{
		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();
			IntPtr page = PdfiumRasterizer.LoadPage(source.Handle, pageIndex);

			try
			{
				// An annotation that doesn't say how it looks, such as a highlight, would be lost
				if (!PdfiumFields.Show(page, pageIndex, this.renderTimeout) && PdfiumNative.CountAnnotations(page) > 0)
				{
					PdfiumFields.MakeLooks(page, pageIndex, this.renderTimeout);
				}

				if (PdfiumNative.FlattenPage(page, PdfiumRasterizer.FlattenForPrinting) == 0)
				{
					throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.FormatPdfComposeStepFlatten(pageIndex + 1));
				}
			}
			finally
			{
				PdfiumNative.ClosePage(page);
			}
		}
	}

	/// <summary>
	/// Says whether a page looks the same once copied into another document, as composing and combining do. It doesn't if
	/// one of its layers is hidden, as PDFium doesn't copy that. Its fields pass for stamps afterwards.
	/// </summary>
	/// <param name="source">The PDF.</param>
	/// <param name="pageIndex">The page.</param>
	/// <returns>Whether it does.</returns>
	private bool LooksTheSameCopied(PdfiumDocument source, int pageIndex)
	{
		PageSize size = source.GetPageSize(pageIndex);
		double scale = Math.Min(PdfiumRasterizer.CheckPixelsPerPoint, PdfiumRasterizer.CheckMaxPixels / Math.Max(size.WidthPoints, size.HeightPoints));
		int width = Math.Max(1, (int)(size.WidthPoints * scale));
		int height = Math.Max(1, (int)(size.HeightPoints * scale));

		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();
			IntPtr copy = PdfiumNative.CreateNewDocument();
			IntPtr original = IntPtr.Zero;
			IntPtr copied = IntPtr.Zero;

			if (copy == IntPtr.Zero)
			{
				throw PdfiumRasterizer.CreateComposeException(ExceptionMessages.PdfComposeStepCreate);
			}

			try
			{
				// Its fields first, as the copy hasn't the form that says how they look
				original = PdfiumRasterizer.LoadPage(source.Handle, pageIndex);
				_ = PdfiumFields.Show(original, pageIndex, this.renderTimeout);
				PdfiumRasterizer.Import(copy, source, [pageIndex]);
				copied = PdfiumRasterizer.LoadPage(copy, 0);

				return this.LookTheSame(original, copied, pageIndex, width, height);
			}
			finally
			{
				if (original != IntPtr.Zero)
				{
					PdfiumNative.ClosePage(original);
				}

				if (copied != IntPtr.Zero)
				{
					PdfiumNative.ClosePage(copied);
				}

				PdfiumNative.CloseDocument(copy);
			}
		}
	}

	/// <summary>
	/// Renders two pages of one size and compares them.
	/// </summary>
	/// <param name="first">One page.</param>
	/// <param name="second">The other.</param>
	/// <param name="pageIndex">Which page it is, for a message.</param>
	/// <param name="width">How wide to render them, in pixels.</param>
	/// <param name="height">How high.</param>
	/// <returns>Whether they look the same.</returns>
	private bool LookTheSame(IntPtr first, IntPtr second, int pageIndex, int width, int height)
	{
		int length = checked((int)RasterBand.Create(width, height, 0, Math.Min(height, PdfiumRasterizer.CheckRows), RasterPixelFormat.Bgra32).ByteCount);
		byte[] one = ArrayPool<byte>.Shared.Rent(length);
		byte[] other = ArrayPool<byte>.Shared.Rent(length);

		try
		{
			fixed (byte* onePixels = one, otherPixels = other)
			{
				for (int top = 0; top < height; top += PdfiumRasterizer.CheckRows)
				{
					RasterBand band = RasterBand.Create(width, height, top, Math.Min(height - top, PdfiumRasterizer.CheckRows), RasterPixelFormat.Bgra32);
					PdfiumDocument.RenderInto(first, pageIndex, band, onePixels, RasterRenderOptions.Default, this.renderTimeout);
					PdfiumDocument.RenderInto(second, pageIndex, band, otherPixels, RasterRenderOptions.Default, this.renderTimeout);

					for (int index = 0; index < band.ByteCount; index++)
					{
						if (Math.Abs(one[index] - other[index]) > PdfiumRasterizer.CheckTolerance)
						{
							return false;
						}
					}
				}
			}

			return true;
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(one);
			ArrayPool<byte>.Shared.Return(other);
		}
	}
}
