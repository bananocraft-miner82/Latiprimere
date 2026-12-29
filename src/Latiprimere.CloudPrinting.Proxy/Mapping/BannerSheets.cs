namespace Latiprimere.CloudPrinting.Proxy.Mapping;

/// <summary>
/// Banner pages, as IPP's <c>job-sheets</c> names them for a printer.
/// </summary>
internal static class BannerSheets
{
	/// <summary>
	/// Gets the keyword for banner pages.
	/// </summary>
	/// <param name="banner">The banner pages.</param>
	/// <returns>The keyword, or <see langword="null"/> for the printer's default.</returns>
	internal static string? ToKeyword(BannerPages banner)
	{
		return banner switch
		{
			BannerPages.None  => "none",
			BannerPages.Start => "job-start-sheet",
			BannerPages.End   => "job-end-sheet",
			BannerPages.Both  => "job-both-sheets",
			_                 => null
		};
	}

	/// <summary>
	/// Reads a keyword.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>The banner pages, or <see langword="null"/> if it is another.</returns>
	internal static BannerPages? FromKeyword(string? keyword)
	{
		return keyword switch
		{
			"none"                                  => BannerPages.None,
			"standard" or "job-start-sheet"         => BannerPages.Start,
			"job-end-sheet"                         => BannerPages.End,
			"job-both-sheet" or "job-both-sheets"   => BannerPages.Both,
			_                                       => null
		};
	}
}
