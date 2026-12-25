using System.Runtime.InteropServices;

namespace Latiprimere.Rendering.Pdfium.Interop;

/// <summary>
/// PDFium's <c>FPDF_FILEWRITE</c>, which <see cref="PdfiumNative.SaveAsCopy"/> writes a document through, with a handle
/// to the managed state after PDFium's own fields: PDFium passes the struct back to the callback, so the state goes
/// with it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PdfiumFileWrite
{
	/// <summary>The struct's version: 1.</summary>
	public int Version;

	/// <summary>Writes a block: the struct, the data and its length, a C <c>unsigned long</c>. Gives non-zero once
	/// written.</summary>
	public delegate* unmanaged[Cdecl]<PdfiumFileWrite*, void*, CULong, int> WriteBlock;

	/// <summary>A <see cref="GCHandle"/> to the stream written to. Not read by PDFium.</summary>
	public IntPtr State;
}
