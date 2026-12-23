using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp;

/// <summary>
/// What a booklet can't be combined with, checked alike wherever a booklet is printed, and the settings it prints
/// with (ADR 0084).
/// </summary>
internal static class BookletRules
{
	/// <summary>
	/// Refuses a booklet with a setting that would undo it, before anything is sent.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="format">The document's format.</param>
	/// <exception cref="ArgumentException">The booklet has more than one page per sheet, sides other than the short
	/// edge's, or copies left uncollated.</exception>
	/// <exception cref="NotSupportedException">The document is raw data, whose pages can't be seen.</exception>
	internal static void Check(PrintOptions options, DocumentFormat format)
	{
		ArgumentNullException.ThrowIfNull(options);

		if (!options.Booklet)
		{
			return;
		}

		if (options.PagesPerSheet > 1)
		{
			throw new ArgumentException(ExceptionMessages.BookletWithPagesPerSheet, nameof(options));
		}

		if (options.Duplex is not (DuplexMode.PrinterDefault or DuplexMode.ShortEdge))
		{
			throw new ArgumentException(ExceptionMessages.FormatBookletWithDuplex(options.Duplex), nameof(options));
		}

		if (options.Collate == false)
		{
			throw new ArgumentException(ExceptionMessages.BookletUncollated, nameof(options));
		}

		if (format == DocumentFormat.Raw)
		{
			throw new NotSupportedException(ExceptionMessages.BookletNotForRawData);
		}
	}

	/// <summary>
	/// Gives a booklet's options the sides and copies it prints with: two-sided on the short edge, so a sheet's back
	/// reads the right way up when it is turned over at the fold, and copies as whole booklets.
	/// </summary>
	/// <param name="options">The job's options, which <see cref="Check"/> has allowed.</param>
	/// <returns>The options to print with; the same options when the job isn't a booklet.</returns>
	internal static PrintOptions WithBookletSides(PrintOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return options.Booklet
			? options with { Duplex = DuplexMode.ShortEdge, Collate = true }
			: options;
	}
}
