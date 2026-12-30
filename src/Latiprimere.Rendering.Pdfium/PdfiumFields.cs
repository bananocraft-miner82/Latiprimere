using Latiprimere.Rendering.Pdfium.Interop;

namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Makes PDFium draw a form's fields with the rest of the page, as they print. On its own it leaves them to the code
/// that lets a user fill them in, so a filled-in form would come out empty.
/// </summary>
/// <remarks>
/// <para>
/// PDFium draws every kind of annotation but a field, so each field is made to pass for a stamp, in the open document
/// only. Those that are hidden, or not for printing, are still left out. PDFium's own way, its form-filling module, can't
/// draw onto a Windows device context.
/// </para>
/// <para>
/// Call each method while holding <see cref="PdfiumLibrary.Lock"/>.
/// </para>
/// </remarks>
internal static unsafe class PdfiumFields
{
	private const string Subtype = "Subtype"; // The key of an annotation's kind
	private const string Stamp = "Stamp";     // A kind PDFium draws just as it looks
	private const string Layer = "OC";        // The key of the layer an annotation is on

	/// <summary>
	/// Makes a loaded page's fields show when it is drawn.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="pageIndex">Its index, for the message if it takes too long.</param>
	/// <param name="timeout">The longest it may take.</param>
	/// <returns>Whether it has fields.</returns>
	/// <exception cref="PrintException">It took too long.</exception>
	internal static bool Show(IntPtr page, int pageIndex, TimeSpan timeout)
	{
		if (!PdfiumFields.Prepare(page, pageIndex, timeout))
		{
			return false;
		}

		PdfiumFields.ForEach(page, static field =>
		{
			// PDFium doesn't say whether an annotation's own layer is hidden, and would draw it
			if (PdfiumNative.HasAnnotationKey(field, PdfiumFields.Layer) != 0)
			{
				_ = PdfiumNative.SetAnnotationFlags(field, PdfiumNative.GetAnnotationFlags(field) | PdfiumConstants.AnnotationHidden);
			}

			_ = PdfiumNative.SetAnnotationText(field, PdfiumFields.Subtype, PdfiumFields.Stamp);
		});

		return true;
	}

	/// <summary>
	/// Gives a loaded page's fields the look of what is filled in, where the PDF leaves that to the viewer, so it isn't
	/// lost when the page is copied without its form. The fields stay fields.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="pageIndex">Its index, for the message if it takes too long.</param>
	/// <param name="timeout">The longest it may take.</param>
	/// <returns>Whether it has fields.</returns>
	/// <exception cref="PrintException">It took too long.</exception>
	internal static bool Prepare(IntPtr page, int pageIndex, TimeSpan timeout)
	{
		bool hasFields = false;
		PdfiumFields.ForEach(page, _ => hasFields = true);

		if (!hasFields)
		{
			return false;
		}

		PdfiumFields.MakeLooks(page, pageIndex, timeout);

		return true;
	}

	/// <summary>
	/// Says whether a loaded page has a field that prints and is on a layer of its own, which may be hidden.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>Whether it has.</returns>
	internal static bool HasLayered(IntPtr page)
	{
		bool isFound = false;

		PdfiumFields.ForEach(page, field =>
		{
			int flags = PdfiumNative.GetAnnotationFlags(field) & (PdfiumConstants.AnnotationPrint | PdfiumConstants.AnnotationHidden);
			isFound |= flags == PdfiumConstants.AnnotationPrint && PdfiumNative.HasAnnotationKey(field, PdfiumFields.Layer) != 0;
		});

		return isFound;
	}

	/// <summary>
	/// Makes PDFium work out how each annotation looks that doesn't say so itself, such as a highlight. It does so when it
	/// draws the page, however small, and keeps it.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="pageIndex">Its index, for the message if it takes too long.</param>
	/// <param name="timeout">The longest it may take.</param>
	/// <exception cref="PrintException">It took too long.</exception>
	internal static void MakeLooks(IntPtr page, int pageIndex, TimeSpan timeout)
	{
		RasterBand band = RasterBand.Create(1, 1, 0, 1, RasterPixelFormat.Bgra32);
		byte* pixel = stackalloc byte[(int)band.ByteCount];
		PdfiumDocument.RenderInto(page, pageIndex, band, pixel, RasterRenderOptions.Default, timeout);
	}

	/// <summary>
	/// Does something with each field on a page.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="action">What to do.</param>
	private static void ForEach(IntPtr page, Action<IntPtr> action)
	{
		int count = PdfiumNative.CountAnnotations(page);

		for (int index = 0; index < count; index++)
		{
			IntPtr annotation = PdfiumNative.GetAnnotation(page, index);

			if (annotation == IntPtr.Zero)
			{
				continue;
			}

			try
			{
				if (PdfiumNative.GetAnnotationSubtype(annotation) == PdfiumConstants.AnnotationWidget)
				{
					action(annotation);
				}
			}
			finally
			{
				PdfiumNative.CloseAnnotation(annotation);
			}
		}
	}
}
