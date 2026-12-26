namespace Latiprimere.Rendering;

/// <summary>
/// How <see cref="IPdfCombiner.Combine"/> combines PDFs.
/// </summary>
public sealed record PdfCombineOptions
{
	private readonly int pageMultiple = 1; // Pages each document but the last is made a multiple of

	/// <summary>
	/// The defaults: each document follows the one before with no blank pages between them.
	/// </summary>
	public static readonly PdfCombineOptions Default = new PdfCombineOptions();

	/// <summary>
	/// Gets the number of pages each document but the last is made a multiple of, with blank pages the size of its last
	/// page, so the next starts on a new sheet: 2 for a two-sided job, or pages per sheet, twice that if two-sided. 1,
	/// the default, adds none.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
	public int PageMultiple
	{
		get
		{
			return this.pageMultiple;
		}

		init
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(PdfCombineOptions.PageMultiple));

			this.pageMultiple = value;
		}
	}
}
