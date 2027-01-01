using System.Globalization;

namespace Latiprimere;

/// <summary>
/// Reads and writes pages as people type them: <c>3</c>, <c>1-3</c>, or <c>5-</c> for page 5 to the end, separated by
/// commas.
/// </summary>
/// <remarks>It says what is wrong as a <see cref="PageRangeFault"/>, for each library to put in its own words.</remarks>
internal static class PageRangeText
{
	/// <summary>What separates the ranges when they are written.</summary>
	private const string WrittenSeparator = ", ";

	/// <summary>Between a range's first and last page.</summary>
	private const char Dash = '-';

	/// <summary>The dash a word processor puts there, which is read the same way.</summary>
	private const char LongDash = '–';

	/// <summary>What separates the ranges. Some keyboards and languages use a semicolon.</summary>
	private static readonly char[] Separators = [',', ';'];

	/// <summary>
	/// Reads the pages typed, in order and not overlapping, as <see cref="PrintOptions.PageRanges"/> takes them.
	/// </summary>
	/// <param name="text">What was typed; empty for all pages.</param>
	/// <returns>The ranges, empty for all pages; what is wrong; and the part that is, or empty.</returns>
	internal static (IReadOnlyList<PageRange> Ranges, PageRangeFault Fault, string Part) Read(string? text)
	{
		List<PageRange> ranges = [];
		string typed = (text ?? string.Empty).Replace(PageRangeText.LongDash, PageRangeText.Dash);

		foreach (string part in typed.Split(PageRangeText.Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (PageRangeText.ReadRange(part) is not PageRange range)
			{
				return ([], PageRangeFault.Invalid, part);
			}

			// Printers take pages in order only, so other orders are refused rather than quietly sorted
			if (ranges.Count > 0 && range.First <= ranges[^1].Last)
			{
				return ([], PageRangeFault.OutOfOrder, part);
			}

			ranges.Add(range);
		}

		return (ranges, PageRangeFault.None, string.Empty);
	}

	/// <summary>
	/// Writes ranges as <see cref="Read"/> reads them.
	/// </summary>
	/// <param name="ranges">The ranges.</param>
	/// <returns>The text; empty for no ranges.</returns>
	internal static string Write(IReadOnlyList<PageRange> ranges)
	{
		ArgumentNullException.ThrowIfNull(ranges);

		return string.Join
		(
			PageRangeText.WrittenSeparator,
			ranges.Select(range => range.Last == int.MaxValue && range.First != range.Last
				? string.Create(CultureInfo.InvariantCulture, $"{range.First}{PageRangeText.Dash}")
				: range.ToString())
		);
	}

	/// <summary>
	/// Reads one range.
	/// </summary>
	/// <param name="part">The range, as typed.</param>
	/// <returns>The range, or <see langword="null"/> if it isn't one.</returns>
	private static PageRange? ReadRange(string part)
	{
		string[] ends = part.Split(PageRangeText.Dash, StringSplitOptions.TrimEntries);

		if (ends.Length > 2 || PageRangeText.ReadPage(ends[0]) is not int first)
		{
			return null;
		}

		// One page, a range to the end, or a range
		int? last = ends.Length == 1 ? first : ends[1].Length == 0 ? int.MaxValue : PageRangeText.ReadPage(ends[1]);

		return last >= first ? new PageRange(first, last.Value) : null;
	}

	/// <summary>
	/// Reads a page number.
	/// </summary>
	/// <param name="text">The number, as typed.</param>
	/// <returns>The page, from 1, or <see langword="null"/> if it isn't one.</returns>
	private static int? ReadPage(string text)
	{
		return WholeNumbers.ReadDigits<int>(text) is int page and >= 1 ? page : null;
	}
}
