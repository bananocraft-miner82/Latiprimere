using System.Globalization;
using System.Resources;

namespace Latiprimere;

/// <summary>
/// The messages of the PDF writer, read from <c>PdfMessages.resx</c> beside it, which each library that links this area
/// embeds under the same name (ADR 0085, D5). Written by hand, as the source generator can't name a class for a file
/// outside the project.
/// </summary>
internal static class PdfMessages
{
	/// <summary>The embedded resources.</summary>
	private static readonly ResourceManager Resources = new ResourceManager("Latiprimere.Common.Pdf.PdfMessages", typeof(PdfMessages).Assembly);

	/// <summary>Gets the message for writing to a finished file.</summary>
	internal static string PdfFileFinished
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfFileFinished));
		}
	}

	/// <summary>Gets the message for starting a page while one is started.</summary>
	internal static string PdfPageAlreadyStarted
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfPageAlreadyStarted));
		}
	}

	/// <summary>Gets the message for drawing with no page started.</summary>
	internal static string PdfPageNotStarted
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfPageNotStarted));
		}
	}

	/// <summary>Gets the message for ending the document with a page started.</summary>
	internal static string PdfPageNotEnded
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfPageNotEnded));
		}
	}

	/// <summary>Gets the message for a document with no pages.</summary>
	internal static string PdfDocumentWithoutPages
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfDocumentWithoutPages));
		}
	}

	/// <summary>Gets the message for an image PDF can't hold.</summary>
	internal static string PdfImageInvalid
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfImageInvalid));
		}
	}

	/// <summary>Gets the message for graphics states saved and restored unevenly.</summary>
	internal static string PdfGraphicsStateUnbalanced
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfGraphicsStateUnbalanced));
		}
	}

	/// <summary>Gets the message for a dash pattern that isn't valid.</summary>
	internal static string PdfDashPatternInvalid
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfDashPatternInvalid));
		}
	}

	/// <summary>Gets the message for drawing while a path is being built.</summary>
	internal static string PdfPathNotPainted
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfPathNotPainted));
		}
	}

	/// <summary>Gets the message for extending or painting a path that isn't started.</summary>
	internal static string PdfPathNotStarted
	{
		get
		{
			return PdfMessages.Get(nameof(PdfMessages.PdfPathNotStarted));
		}
	}

	/// <summary>Formats the message for a header comment that isn't valid.</summary>
	/// <param name="comment">The comment.</param>
	/// <returns>The message.</returns>
	internal static string FormatPdfHeaderCommentInvalid(object? comment)
	{
		return string.Format(CultureInfo.CurrentCulture, PdfMessages.Get("PdfHeaderCommentInvalid"), comment);
	}

	/// <summary>Formats the message for an object that isn't reserved.</summary>
	/// <param name="number">The object's number.</param>
	/// <returns>The message.</returns>
	internal static string FormatPdfObjectNotReserved(object? number)
	{
		return string.Format(CultureInfo.CurrentCulture, PdfMessages.Get("PdfObjectNotReserved"), number);
	}

	/// <summary>Formats the message for an object reserved and never written.</summary>
	/// <param name="number">The object's number.</param>
	/// <returns>The message.</returns>
	internal static string FormatPdfObjectNotWritten(object? number)
	{
		return string.Format(CultureInfo.CurrentCulture, PdfMessages.Get("PdfObjectNotWritten"), number);
	}

	/// <summary>Formats the message for a character Courier can't show.</summary>
	/// <param name="code">The character's code, such as U+0100.</param>
	/// <param name="index">Its position.</param>
	/// <returns>The message.</returns>
	internal static string FormatPdfTextCharacterUnsupported(object? code, object? index)
	{
		return string.Format(CultureInfo.CurrentCulture, PdfMessages.Get("PdfTextCharacterUnsupported"), code, index);
	}

	/// <summary>Reads one message.</summary>
	/// <param name="name">Its name.</param>
	/// <returns>The message.</returns>
	private static string Get(string name)
	{
		return PdfMessages.Resources.GetString(name, CultureInfo.CurrentUICulture) ?? name;
	}
}
