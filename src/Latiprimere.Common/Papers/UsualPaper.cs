using System.Globalization;

namespace Latiprimere;

/// <summary>
/// The paper people use where they are, for a document whose paper neither the job nor a printer gives.
/// </summary>
internal static class UsualPaper
{
	/// <summary>
	/// The countries and territories where Letter is usual, by their ISO 3166 codes, as Unicode's CLDR lists them
	/// (its <c>paperSize</c> of <c>US-Letter</c>). Everywhere else uses A4.
	/// </summary>
	private static readonly HashSet<string> LetterRegions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"BZ", "CA", "CL", "CO", "CR", "GT", "MX", "NI", "PA", "PH", "PR", "SV", "US", "VE"
	};

	/// <summary>
	/// Gives the paper usual in the country this computer is set to.
	/// </summary>
	/// <returns>Letter or A4.</returns>
	internal static MediaSize GetForThisComputer()
	{
		return UsualPaper.Get(RegionInfo.CurrentRegion);
	}

	/// <summary>
	/// Gives the paper usual in a country.
	/// </summary>
	/// <param name="region">The country.</param>
	/// <returns>Letter or A4.</returns>
	internal static MediaSize Get(RegionInfo region)
	{
		ArgumentNullException.ThrowIfNull(region);

		return UsualPaper.LetterRegions.Contains(region.TwoLetterISORegionName) ? MediaSize.Letter : MediaSize.A4;
	}
}
