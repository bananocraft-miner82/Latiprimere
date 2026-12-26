using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Rendering.Resources;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// Takes from a page the part a receipt printer can print: the middle of its paper, as many dots wide as it has
/// (ADR 0090, D6).
/// </summary>
internal static class ReceiptPaper
{
	/// <summary>
	/// Takes the part of a page a printer prints, as far across as anything is printed, so the white to the right of it
	/// isn't sent. It is as tall as the page, so the paper is fed as far.
	/// </summary>
	/// <param name="page">The page's dots.</param>
	/// <param name="number">The page's number, from 1, for the message.</param>
	/// <param name="paperWidth">How many dots across the printer prints.</param>
	/// <returns>The part, no wider than <paramref name="paperWidth"/>.</returns>
	/// <exception cref="DocumentLayoutException">Something is printed outside it.</exception>
	internal static MonochromeImage Take(MonochromeImage page, int number, int paperWidth)
	{
		// Where the printer's first dot is on the page: left of it, where the page is narrower
		int left = (int)Math.Floor((page.Width - paperWidth) / 2.0);
		(int first, int last) = ReceiptPaper.FindPrinted(page);

		if (last >= 0 && (first < left || last >= left + paperWidth))
		{
			throw new DocumentLayoutException(ExceptionMessages.FormatReceiptTooWide(number, first + 1, last + 1, page.Width, Math.Max(0, left) + 1, Math.Min(page.Width, left + paperWidth)));
		}

		int width = Math.Max(1, last - left + 1);
		int bytesPerRow = (width + 7) / 8;
		byte[] rows = new byte[bytesPerRow * page.Height];

		for (int y = 0; y < page.Height; y++)
		{
			ReceiptPaper.CopyBits(page.GetRow(y), left, rows.AsSpan(y * bytesPerRow, bytesPerRow));
		}

		return MonochromeImage.FromPackedRows(rows, width, page.Height);
	}

	/// <summary>
	/// Finds the first and last columns with anything printed in them, or -1 for both where nothing is.
	/// </summary>
	private static (int First, int Last) FindPrinted(MonochromeImage page)
	{
		// Every row laid over the others
		byte[] any = new byte[page.BytesPerRow];

		for (int y = 0; y < page.Height; y++)
		{
			ReadOnlySpan<byte> row = page.GetRow(y);

			for (int index = 0; index < any.Length; index++)
			{
				any[index] |= row[index];
			}
		}

		int first = -1;
		int last = -1;

		for (int x = 0; x < page.Width; x++)
		{
			if ((any[x / 8] & (0x80 >> (x % 8))) != 0)
			{
				first = first < 0 ? x : first;
				last = x;
			}
		}

		return (first, last);
	}

	/// <summary>
	/// Copies a row's dots from a column on, which may be before its first, where they're white.
	/// </summary>
	private static void CopyBits(ReadOnlySpan<byte> row, int from, Span<byte> output)
	{
		int offset = from >> 3; // Rounded down, for a negative column too
		int shift = from & 7;

		for (int index = 0; index < output.Length; index++)
		{
			int high = offset + index >= 0 && offset + index < row.Length ? row[offset + index] : 0;
			int low = offset + index + 1 >= 0 && offset + index + 1 < row.Length ? row[offset + index + 1] : 0;
			output[index] = (byte)(((high << 8) | low) >> (8 - shift));
		}
	}
}
