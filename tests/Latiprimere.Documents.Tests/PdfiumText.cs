using System.Runtime.InteropServices;
using Latiprimere.Rendering.Pdfium.Interop;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Reads a PDF page's text back through PDFium's text API, as a reader copies or searches it, so the embedded fonts'
/// <c>ToUnicode</c> maps and positions are checked by PDF's own reader (ADR 0089, D13).
/// </summary>
internal static unsafe partial class PdfiumText
{
	/// <summary>
	/// Reads a page's text.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <returns>Its text, as PDFium extracts it.</returns>
	public static string Read(byte[] pdf, int pageIndex = 0)
	{
		return PdfiumText.WithTextPage(pdf, pageIndex, text =>
		{
			int count = PdfiumText.CountChars(text);
			ushort[] buffer = new ushort[count + 1];
			int written = PdfiumText.GetText(text, 0, count, buffer);

			return new string(buffer.Take(Math.Max(0, written - 1)).Select(unit => (char)unit).ToArray());
		});
	}

	/// <summary>
	/// Reads each character of a page and the box PDFium puts it in.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <returns>Each character, a UTF-16 code unit, and its box in points from the page's bottom left.</returns>
	public static List<(char Character, double Left, double Right, double Bottom, double Top)> ReadBoxes(byte[] pdf, int pageIndex = 0)
	{
		return PdfiumText.WithTextPage(pdf, pageIndex, text =>
		{
			List<(char Character, double Left, double Right, double Bottom, double Top)> boxes = [];
			int count = PdfiumText.CountChars(text);

			for (int index = 0; index < count; index++)
			{
				_ = PdfiumText.GetCharBox(text, index, out double left, out double right, out double bottom, out double top);
				boxes.Add(((char)PdfiumText.GetUnicode(text, index), left, right, bottom, top));
			}

			return boxes;
		});
	}

	/// <summary>
	/// Opens a page's text, holding PDFium's lock, as every PDFium call in the process must.
	/// </summary>
	/// <typeparam name="T">What's read.</typeparam>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page.</param>
	/// <param name="read">Reads the text page.</param>
	/// <returns>What it read.</returns>
	private static T WithTextPage<T>(byte[] pdf, int pageIndex, Func<IntPtr, T> read)
	{
		using (PdfiumLibrary.Lock.EnterScope())
		{
			PdfiumLibrary.EnsureInitialised();

			fixed (byte* data = pdf)
			{
				IntPtr document = PdfiumNative.LoadMemDocument(data, (nuint)pdf.Length, null);

				if (document == IntPtr.Zero)
				{
					throw new InvalidOperationException("PDFium couldn't open the PDF: error " + PdfiumNative.GetLastError() + ".");
				}

				try
				{
					IntPtr page = PdfiumNative.LoadPage(document, pageIndex);
					IntPtr text = PdfiumText.LoadPage(page);

					try
					{
						return read(text);
					}
					finally
					{
						PdfiumText.ClosePage(text);
						PdfiumNative.ClosePage(page);
					}
				}
				finally
				{
					PdfiumNative.CloseDocument(document);
				}
			}
		}
	}

	/// <summary>FPDFText_LoadPage: a page's text.</summary>
	/// <param name="page">The page handle.</param>
	/// <returns>The text page handle.</returns>
	[LibraryImport(PdfiumNative.LibraryName, EntryPoint = "FPDFText_LoadPage")]
	private static partial IntPtr LoadPage(IntPtr page);

	/// <summary>FPDFText_ClosePage.</summary>
	/// <param name="text">The text page handle.</param>
	[LibraryImport(PdfiumNative.LibraryName, EntryPoint = "FPDFText_ClosePage")]
	private static partial void ClosePage(IntPtr text);

	/// <summary>FPDFText_CountChars.</summary>
	/// <param name="text">The text page handle.</param>
	/// <returns>How many characters it has.</returns>
	[LibraryImport(PdfiumNative.LibraryName, EntryPoint = "FPDFText_CountChars")]
	private static partial int CountChars(IntPtr text);

	/// <summary>FPDFText_GetText: characters as UTF-16, and a terminating zero.</summary>
	/// <param name="text">The text page handle.</param>
	/// <param name="start">The first character.</param>
	/// <param name="count">How many.</param>
	/// <param name="result">Receives them; one longer than <paramref name="count"/>.</param>
	/// <returns>The code units written, the zero included.</returns>
	[LibraryImport(PdfiumNative.LibraryName, EntryPoint = "FPDFText_GetText")]
	private static partial int GetText(IntPtr text, int start, int count, [Out] ushort[] result);

	/// <summary>FPDFText_GetUnicode.</summary>
	/// <param name="text">The text page handle.</param>
	/// <param name="index">The character.</param>
	/// <returns>Its code unit.</returns>
	[LibraryImport(PdfiumNative.LibraryName, EntryPoint = "FPDFText_GetUnicode")]
	private static partial uint GetUnicode(IntPtr text, int index);

	/// <summary>FPDFText_GetCharBox: the box of a character's glyph.</summary>
	/// <param name="text">The text page handle.</param>
	/// <param name="index">The character.</param>
	/// <param name="left">Receives its left, in points.</param>
	/// <param name="right">Receives its right.</param>
	/// <param name="bottom">Receives its bottom.</param>
	/// <param name="top">Receives its top.</param>
	/// <returns>Non-zero on success.</returns>
	[LibraryImport(PdfiumNative.LibraryName, EntryPoint = "FPDFText_GetCharBox")]
	private static partial int GetCharBox(IntPtr text, int index, out double left, out double right, out double bottom, out double top);
}
