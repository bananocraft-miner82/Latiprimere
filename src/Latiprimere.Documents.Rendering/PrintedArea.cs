using Latiprimere.Documents.Commands;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// The part of a page with anything printed on it, so that its white margins needn't be sent.
/// </summary>
/// <param name="Left">Its left on the page, in dots: a whole number of bytes, so that rows are copied as they are.</param>
/// <param name="Top">Its top on the page, in dots.</param>
/// <param name="Image">Its dots.</param>
internal sealed record PrintedArea(int Left, int Top, MonochromeImage Image)
{
	/// <summary>
	/// Finds the part of a page with anything printed on it.
	/// </summary>
	/// <param name="page">The page's dots.</param>
	/// <returns>The part, or <see langword="null"/> if the page is blank.</returns>
	internal static PrintedArea? Find(MonochromeImage page)
	{
		int top = page.Height;
		int bottom = -1;
		int first = page.BytesPerRow;
		int last = -1;

		for (int y = 0; y < page.Height; y++)
		{
			ReadOnlySpan<byte> row = page.GetRow(y);
			int start = row.IndexOfAnyExcept((byte)0);

			if (start < 0)
			{
				continue;
			}

			top = Math.Min(top, y);
			bottom = y;
			first = Math.Min(first, start);
			last = Math.Max(last, row.LastIndexOfAnyExcept((byte)0));
		}

		if (bottom < 0)
		{
			return null;
		}

		int bytesPerRow = last - first + 1;
		int height = bottom - top + 1;
		byte[] rows = new byte[bytesPerRow * height];

		for (int y = 0; y < height; y++)
		{
			page.GetRow(top + y).Slice(first, bytesPerRow).CopyTo(rows.AsSpan(y * bytesPerRow));
		}

		int left = first * 8;

		return new PrintedArea(left, top, MonochromeImage.FromPackedRows(rows, Math.Min(bytesPerRow * 8, page.Width - left), height));
	}
}
