using System.Runtime.InteropServices;

namespace Latiprimere.Rendering.Pdfium.Interop;

/// <summary>
/// Source-generated declarations for the PDFium functions Latiprimere uses (fpdfview.h).
/// </summary>
/// <remarks>
/// PDFium is not thread-safe: every call must be made while holding <see cref="PdfiumLibrary.Lock"/>.
/// </remarks>
internal static unsafe partial class PdfiumNative
{
	/// <summary>The PDFium library name; resolves to pdfium.dll, libpdfium.so or libpdfium.dylib.</summary>
	internal const string LibraryName = "pdfium";

	/// <summary>FPDF_LoadMemDocument64: opens a document from memory that must stay valid until it is closed.</summary>
	/// <param name="data">The document bytes.</param>
	/// <param name="size">The number of bytes.</param>
	/// <param name="password">The password, or null.</param>
	/// <returns>The document handle, or zero on failure.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_LoadMemDocument64", StringMarshalling = StringMarshalling.Utf8)]
	internal static partial IntPtr LoadMemDocument(byte* data, nuint size, string? password);

	/// <summary>FPDF_CloseDocument.</summary>
	/// <param name="document">The document handle.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_CloseDocument")]
	internal static partial void CloseDocument(IntPtr document);

	/// <summary>FPDF_GetLastError: the reason the last load failed.</summary>
	/// <returns>An FPDF_ERR_* code.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_GetLastError")]
	internal static partial uint GetLastError();

	/// <summary>FPDF_GetPageCount.</summary>
	/// <param name="document">The document handle.</param>
	/// <returns>The number of pages.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_GetPageCount")]
	internal static partial int GetPageCount(IntPtr document);

	/// <summary>FPDF_GetPageSizeByIndexF: a page's size without loading it.</summary>
	/// <param name="document">The document handle.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="size">Receives the width and height in points.</param>
	/// <returns>Non-zero on success.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_GetPageSizeByIndexF")]
	internal static partial int GetPageSizeByIndex(IntPtr document, int pageIndex, out PdfiumSize size);

	/// <summary>FPDF_LoadPage.</summary>
	/// <param name="document">The document handle.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>The page handle, or zero on failure.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_LoadPage")]
	internal static partial IntPtr LoadPage(IntPtr document, int pageIndex);

	/// <summary>FPDF_ClosePage.</summary>
	/// <param name="page">The page handle.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_ClosePage")]
	internal static partial void ClosePage(IntPtr page);

	/// <summary>FPDFBitmap_CreateEx: a bitmap over caller-owned memory.</summary>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="format">An FPDFBitmap_* format.</param>
	/// <param name="firstScan">The caller's buffer.</param>
	/// <param name="stride">Bytes per row.</param>
	/// <returns>The bitmap handle, or zero on failure.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFBitmap_CreateEx")]
	internal static partial IntPtr CreateBitmap(int width, int height, int format, byte* firstScan, int stride);

	/// <summary>FPDFBitmap_FillRect. Returns a BOOL in newer PDFium and void in older; the result is ignored.</summary>
	/// <param name="bitmap">The bitmap handle.</param>
	/// <param name="left">The left edge.</param>
	/// <param name="top">The top edge.</param>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <param name="color">The colour as 0xAARRGGBB.</param>
	/// <returns>Ignored.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFBitmap_FillRect")]
	internal static partial int FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

	/// <summary>
	/// FPDF_RenderPageBitmap_Start: renders a page into a bitmap, clipped to the bitmap's bounds, asking the pause
	/// between steps whether to stop for now.
	/// </summary>
	/// <param name="bitmap">The bitmap handle.</param>
	/// <param name="page">The page handle.</param>
	/// <param name="startX">Where the page's left edge falls in the bitmap.</param>
	/// <param name="startY">Where the page's top edge falls in the bitmap.</param>
	/// <param name="sizeX">The width the whole page is rendered at.</param>
	/// <param name="sizeY">The height the whole page is rendered at.</param>
	/// <param name="rotate">Extra rotation in quarter turns.</param>
	/// <param name="flags">FPDF_* render flags.</param>
	/// <param name="pause">The pause.</param>
	/// <returns>An FPDF_RENDER_* status.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_RenderPageBitmap_Start")]
	internal static partial int RenderPageBitmapStart
	(
		IntPtr       bitmap,
		IntPtr       page,
		int          startX,
		int          startY,
		int          sizeX,
		int          sizeY,
		int          rotate,
		int          flags,
		PdfiumPause* pause
	);

	/// <summary>FPDF_RenderPage_Continue: carries on rendering a page that paused.</summary>
	/// <param name="page">The page handle.</param>
	/// <param name="pause">The pause.</param>
	/// <returns>An FPDF_RENDER_* status.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_RenderPage_Continue")]
	internal static partial int RenderPageContinue(IntPtr page, PdfiumPause* pause);

	/// <summary>FPDF_RenderPage_Close: ends a page's progressive rendering, finished or not, and frees its state.</summary>
	/// <param name="page">The page handle.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_RenderPage_Close")]
	internal static partial void RenderPageClose(IntPtr page);

	/// <summary>FPDFBitmap_Destroy. Does not free caller-owned memory.</summary>
	/// <param name="bitmap">The bitmap handle.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDFBitmap_Destroy")]
	internal static partial void DestroyBitmap(IntPtr bitmap);

	/// <summary>FPDF_InitLibrary: must be called once before anything else.</summary>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_InitLibrary")]
	internal static partial void InitLibrary();

	/// <summary>
	/// FPDF_RenderPage: draws a page onto a Windows device context as GDI calls. Exported only by Windows builds.
	/// </summary>
	/// <param name="deviceContext">The device context (HDC).</param>
	/// <param name="page">The page handle.</param>
	/// <param name="x">The left of the rectangle, in device units.</param>
	/// <param name="y">The top of the rectangle, in device units.</param>
	/// <param name="width">The rectangle's width, in device units.</param>
	/// <param name="height">The rectangle's height, in device units.</param>
	/// <param name="rotate">Quarter turns clockwise, 0 to 3.</param>
	/// <param name="flags">FPDF_* render flags.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_RenderPage")]
	internal static partial void RenderPage(IntPtr deviceContext, IntPtr page, int x, int y, int width, int height, int rotate, int flags);

	/// <summary>
	/// FPDF_SetPrintMode: how <see cref="RenderPage"/> draws onto a printer. Exported only by Windows builds.
	/// </summary>
	/// <param name="mode">An FPDF_PRINTMODE_* value.</param>
	/// <returns>Non-zero on success.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_SetPrintMode")]
	internal static partial int SetPrintMode(int mode);

	/// <summary>Creates an empty document, for <see cref="ImportPages"/> to fill (ADR 0087).</summary>
	/// <returns>The document, or zero if it couldn't be made.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_CreateNewDocument")]
	internal static partial IntPtr CreateNewDocument();

	/// <summary>Imports pages of one document into another.</summary>
	/// <param name="destination">The document the pages go into.</param>
	/// <param name="source">The document they come from.</param>
	/// <param name="pageRange">Which pages, such as "1,3,5-7", or null for every page.</param>
	/// <param name="index">Where in <paramref name="destination"/> they go.</param>
	/// <returns>Non-zero once imported.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_ImportPages")]
	internal static partial int ImportPages(IntPtr destination, IntPtr source, byte* pageRange, int index);

	/// <summary>Adds a blank page.</summary>
	/// <param name="document">The document.</param>
	/// <param name="index">Where the page goes.</param>
	/// <param name="width">Its width, in points.</param>
	/// <param name="height">Its height, in points.</param>
	/// <returns>The page, to close with <see cref="ClosePage"/>, or zero if it couldn't be made.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_New")]
	internal static partial IntPtr NewPage(IntPtr document, int index, double width, double height);

	/// <summary>Writes a document out through a callback.</summary>
	/// <param name="document">The document.</param>
	/// <param name="fileWrite">The callback, and the state it needs.</param>
	/// <param name="flags">How to save: 0 for a whole new file. A C <c>unsigned long</c>, 32 bits on Windows and 64
	/// elsewhere.</param>
	/// <returns>Non-zero once written.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_SaveAsCopy")]
	internal static partial int SaveAsCopy(IntPtr document, PdfiumFileWrite* fileWrite, CULong flags);

	/// <summary>Imports pages by their indices, in any order and more than once (ADR 0098).</summary>
	/// <param name="destination">The document the pages go into.</param>
	/// <param name="source">The document they come from.</param>
	/// <param name="pageIndices">Which pages, from 0.</param>
	/// <param name="length">How many of them. A C <c>unsigned long</c>, as in <see cref="SaveAsCopy"/>.</param>
	/// <param name="index">Where in <paramref name="destination"/> they go.</param>
	/// <returns>Non-zero once imported.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_ImportPagesByIndex")]
	internal static partial int ImportPagesByIndex(IntPtr destination, IntPtr source, int* pageIndices, CULong length, int index);

	/// <summary>Makes a document with several of another's pages on each page, in a grid, each as one form object that
	/// can then be moved. With one page to a page there are no form objects.</summary>
	/// <param name="source">The document whose pages are placed.</param>
	/// <param name="width">The new pages' width, in points.</param>
	/// <param name="height">Their height.</param>
	/// <param name="columns">The pages across.</param>
	/// <param name="rows">The pages down.</param>
	/// <returns>The new document, to close with <see cref="CloseDocument"/>, or zero if it couldn't be made.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_ImportNPagesToOne")]
	internal static partial IntPtr ImportPagesToOne(IntPtr source, float width, float height, nuint columns, nuint rows);

	/// <summary>Makes a page's annotations and form fields part of its content.</summary>
	/// <param name="page">The page.</param>
	/// <param name="usage">For what: 1 for printing.</param>
	/// <returns>0 if it failed, 1 once done, or 2 if there was nothing to do.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_Flatten")]
	internal static partial int FlattenPage(IntPtr page, int usage);

	/// <summary>Says how a document is encrypted, whether or not opening it took a password.</summary>
	/// <param name="document">The document.</param>
	/// <returns>The revision of its encryption, or <see cref="PdfiumConstants.NotEncrypted"/>.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_GetSecurityHandlerRevision")]
	internal static partial int GetSecurityRevision(IntPtr document);

	/// <summary>Says what kind of form a document has.</summary>
	/// <param name="document">The document.</param>
	/// <returns>0 for none.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDF_GetFormType")]
	internal static partial int GetFormType(IntPtr document);

	/// <summary>Counts a page's annotations, its form fields among them.</summary>
	/// <param name="page">The page.</param>
	/// <returns>How many it has.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_GetAnnotCount")]
	internal static partial int CountAnnotations(IntPtr page);

	/// <summary>Gets one of a page's annotations.</summary>
	/// <param name="page">The page.</param>
	/// <param name="index">Which, from 0.</param>
	/// <returns>The annotation, to close with <see cref="CloseAnnotation"/>, or zero if it couldn't be read.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_GetAnnot")]
	internal static partial IntPtr GetAnnotation(IntPtr page, int index);

	/// <summary>Closes an annotation, which stays on its page.</summary>
	/// <param name="annotation">The annotation.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_CloseAnnot")]
	internal static partial void CloseAnnotation(IntPtr annotation);

	/// <summary>Gets what kind an annotation is.</summary>
	/// <param name="annotation">The annotation.</param>
	/// <returns>An FPDF_ANNOT_* number.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFAnnot_GetSubtype")]
	internal static partial int GetAnnotationSubtype(IntPtr annotation);

	/// <summary>Says whether an annotation's dictionary has a key.</summary>
	/// <param name="annotation">The annotation.</param>
	/// <param name="key">The key.</param>
	/// <returns>Non-zero if it has.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFAnnot_HasKey", StringMarshalling = StringMarshalling.Utf8)]
	internal static partial int HasAnnotationKey(IntPtr annotation, string key);

	/// <summary>Sets a text in an annotation's dictionary.</summary>
	/// <param name="annotation">The annotation.</param>
	/// <param name="key">Its key.</param>
	/// <param name="value">The text, which PDFium takes as UTF-16 on every system.</param>
	/// <returns>Non-zero once set.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFAnnot_SetStringValue")]
	internal static partial int SetAnnotationText(IntPtr annotation, [MarshalAs(UnmanagedType.LPUTF8Str)] string key, [MarshalAs(UnmanagedType.LPWStr)] string value);

	/// <summary>Gets an annotation's flags, such as whether it is hidden.</summary>
	/// <param name="annotation">The annotation.</param>
	/// <returns>FPDF_ANNOT_FLAG_* flags.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFAnnot_GetFlags")]
	internal static partial int GetAnnotationFlags(IntPtr annotation);

	/// <summary>Sets an annotation's flags.</summary>
	/// <param name="annotation">The annotation.</param>
	/// <param name="flags">FPDF_ANNOT_FLAG_* flags.</param>
	/// <returns>Non-zero once set.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFAnnot_SetFlags")]
	internal static partial int SetAnnotationFlags(IntPtr annotation, int flags);

	/// <summary>Counts a page's objects.</summary>
	/// <param name="page">The page.</param>
	/// <returns>How many it has.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_CountObjects")]
	internal static partial int CountObjects(IntPtr page);

	/// <summary>Gets one of a page's objects, which stays the page's.</summary>
	/// <param name="page">The page.</param>
	/// <param name="index">Which, from 0, the first drawn first.</param>
	/// <returns>The object, or zero if there is none.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_GetObject")]
	internal static partial IntPtr GetObject(IntPtr page, int index);

	/// <summary>Takes an object off a page, to free with <see cref="DestroyObject"/>.</summary>
	/// <param name="page">The page.</param>
	/// <param name="pageObject">The object.</param>
	/// <returns>Non-zero once taken.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_RemoveObject")]
	internal static partial int RemoveObject(IntPtr page, IntPtr pageObject);

	/// <summary>Frees an object that is on no page.</summary>
	/// <param name="pageObject">The object.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPageObj_Destroy")]
	internal static partial void DestroyObject(IntPtr pageObject);

	/// <summary>Sets where an object goes on its page.</summary>
	/// <param name="pageObject">The object.</param>
	/// <param name="matrix">Where.</param>
	/// <returns>Non-zero once set.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPageObj_SetMatrix")]
	internal static partial int SetObjectMatrix(IntPtr pageObject, PdfiumMatrix* matrix);

	/// <summary>Sets a page's size.</summary>
	/// <param name="page">The page.</param>
	/// <param name="left">Its left edge, in points.</param>
	/// <param name="bottom">Its bottom edge.</param>
	/// <param name="right">Its right edge.</param>
	/// <param name="top">Its top edge.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_SetMediaBox")]
	internal static partial void SetMediaBox(IntPtr page, float left, float bottom, float right, float top);

	/// <summary>Makes a rectangle, on no page yet.</summary>
	/// <param name="x">Its left, in points.</param>
	/// <param name="y">Its bottom.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <returns>The rectangle, or zero if it couldn't be made.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPageObj_CreateNewRect")]
	internal static partial IntPtr NewRectangle(float x, float y, float width, float height);

	/// <summary>Sets the colour an object is filled with.</summary>
	/// <param name="pageObject">The object.</param>
	/// <param name="red">Red, 0 to 255.</param>
	/// <param name="green">Green.</param>
	/// <param name="blue">Blue.</param>
	/// <param name="alpha">How opaque it is, 255 for wholly.</param>
	/// <returns>Non-zero once set.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPageObj_SetFillColor")]
	internal static partial int SetFillColor(IntPtr pageObject, uint red, uint green, uint blue, uint alpha);

	/// <summary>Sets how a shape is drawn.</summary>
	/// <param name="path">The shape.</param>
	/// <param name="fillMode">0 for no fill, 1 for even-odd, 2 for winding.</param>
	/// <param name="stroke">Non-zero for an outline.</param>
	/// <returns>Non-zero once set.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPath_SetDrawMode")]
	internal static partial int SetDrawMode(IntPtr path, int fillMode, int stroke);

	/// <summary>Sets how an object's colours mix with what is under it.</summary>
	/// <param name="pageObject">The object.</param>
	/// <param name="blendMode">The PDF blend mode's name, such as <c>Saturation</c>.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPageObj_SetBlendMode", StringMarshalling = StringMarshalling.Utf8)]
	internal static partial void SetBlendMode(IntPtr pageObject, string blendMode);

	/// <summary>Puts an object on a page, over what is there. The page then owns it.</summary>
	/// <param name="page">The page.</param>
	/// <param name="pageObject">The object.</param>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_InsertObject")]
	internal static partial void InsertObject(IntPtr page, IntPtr pageObject);

	/// <summary>Writes a page's objects back into its document. Without it, changes to them are lost.</summary>
	/// <param name="page">The page.</param>
	/// <returns>Non-zero once written.</returns>
	[LibraryImport(LibraryName, EntryPoint = "FPDFPage_GenerateContent")]
	internal static partial int GenerateContent(IntPtr page);
}
