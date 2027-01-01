namespace Latiprimere.Rendering.Pdfium.Interop;

/// <summary>
/// Constants from PDFium's public headers.
/// </summary>
internal static class PdfiumConstants
{
	/// <summary>FPDF_ERR_PASSWORD: the document needs a password.</summary>
	internal const uint ErrorPassword = 4;

	/// <summary>
	/// FPDFBitmap_BGRx: 4 bytes per pixel, B G R and an unused byte. (2 is FPDFBitmap_BGR, 3 bytes per pixel.)
	/// </summary>
	internal const int BitmapFormatBgrx = 3;

	/// <summary>FPDFBitmap_Gray: 1 byte per pixel of grey.</summary>
	internal const int BitmapFormatGray = 1;

	/// <summary>FPDF_ANNOT: render annotations.</summary>
	internal const int RenderAnnotations = 0x01;

	/// <summary>FPDF_GRAYSCALE: render in shades of grey.</summary>
	internal const int RenderGrayscale = 0x08;

	/// <summary>FPDF_PRINTING: render for printing, honouring print-only content.</summary>
	internal const int RenderPrinting = 0x800;

	/// <summary>FPDF_RENDER_NO_SMOOTHTEXT: text without anti-aliasing.</summary>
	internal const int RenderNoSmoothText = 0x1000;

	/// <summary>FPDF_RENDER_NO_SMOOTHIMAGE: images scaled without smoothing.</summary>
	internal const int RenderNoSmoothImage = 0x2000;

	/// <summary>FPDF_RENDER_NO_SMOOTHPATH: lines and shapes without anti-aliasing.</summary>
	internal const int RenderNoSmoothPath = 0x4000;

	/// <summary>Opaque white in 0xAARRGGBB form.</summary>
	internal const uint White = 0xFFFFFFFF;

	/// <summary>FPDF_RENDER_TOBECONTINUED: progressive rendering paused, and can carry on.</summary>
	internal const int RenderToBeContinued = 1;

	/// <summary>FPDF_ANNOT_WIDGET: a form field.</summary>
	internal const int AnnotationWidget = 20;

	/// <summary>FPDF_ANNOT_FLAG_HIDDEN: neither shown nor printed.</summary>
	internal const int AnnotationHidden = 0x02;

	/// <summary>FPDF_ANNOT_FLAG_PRINT: printed, unless it is hidden.</summary>
	internal const int AnnotationPrint = 0x04;

	/// <summary>What <see cref="PdfiumNative.GetSecurityRevision"/> gives for a document that isn't encrypted.</summary>
	internal const int NotEncrypted = -1;

	/// <summary>FPDF_PRINTMODE_EMF: <see cref="PdfiumNative.RenderPage"/> draws a page as GDI calls, the mode Chromium
	/// prints with (ADR 0071).</summary>
	internal const int PrintModeEmf = 0;
}
