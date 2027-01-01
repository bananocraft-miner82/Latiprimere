using System.Globalization;

namespace Latiprimere;

/// <summary>
/// Numbers as people type them.
/// </summary>
internal static class TypedNumbers
{
	/// <summary>The minus sign that some languages write a number with, such as Swedish.</summary>
	private const char Minus = '\u2212';

	/// <summary>
	/// Reads a number with a decimal point or a decimal comma, whichever the culture has, as many type the other. Thousands
	/// can't be grouped, or "12.5" would be 125 where the comma is the decimal separator.
	/// </summary>
	/// <remarks>
	/// What the culture itself writes is read too: Persian and Arabic have a decimal separator of their own, and write an
	/// invisible mark before a minus, as Hebrew does, which says which way the text runs.
	/// </remarks>
	/// <param name="text">What was typed, or <see langword="null"/>.</param>
	/// <param name="culture">The culture it was typed in.</param>
	/// <returns>The number, or <see langword="null"/> if it isn't one, or is too large.</returns>
	internal static decimal? Read(string? text, CultureInfo culture)
	{
		ArgumentNullException.ThrowIfNull(culture);

		const NumberStyles styles = NumberStyles.AllowDecimalPoint
									| NumberStyles.AllowLeadingSign
									| NumberStyles.AllowLeadingWhite
									| NumberStyles.AllowTrailingWhite;

		string plain = string.Concat((text ?? string.Empty).Where(character => char.GetUnicodeCategory(character) != UnicodeCategory.Format))
			.Replace(culture.NumberFormat.NumberDecimalSeparator, ".", StringComparison.Ordinal)
			.Replace(',', '.')
			.Replace(TypedNumbers.Minus, '-');

		return decimal.TryParse(plain, styles, CultureInfo.InvariantCulture, out decimal number) ? number : null;
	}
}
