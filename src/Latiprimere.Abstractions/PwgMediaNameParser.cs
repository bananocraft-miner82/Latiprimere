using System.Globalization;
using System.Text.RegularExpressions;

namespace Latiprimere;

/// <summary>
/// Reads PWG 5101.1 self-describing media names, such as <c>iso_a4_210x297mm</c>, into media sizes, for
/// <see cref="MediaSize.FromPwgName"/>.
/// </summary>
/// <remarks>
/// A self-describing name has three parts separated by underscores: a class (<c>iso</c>, <c>na</c>, <c>jis</c>,
/// <c>custom</c> and so on), a size name, and the dimensions in inches or millimetres, width first.
/// </remarks>
internal static partial class PwgMediaNameParser
{
	/// <summary>The class of names that have no standard size name.</summary>
	internal const string CustomClass = "custom";

	/// <summary>Millimetres in an inch.</summary>
	private const decimal MillimetersPerInch = 25.4m;

	/// <summary>
	/// Reads a self-describing media name, whatever its size name.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>
	/// The size, with the size name between the class and the dimensions, such as <c>a4</c> or <c>min</c>; or
	/// <see langword="null"/> if the name isn't self-describing, or gives dimensions no paper has.
	/// </returns>
	internal static (MediaSize Size, string SizeName)? Read(string name)
	{
		// Class first, dimensions last; the size name in between may itself hold underscores
		string[] parts = name.Split('_');

		if (parts.Length < 3)
		{
			return null;
		}

		Match dimensions = PwgMediaNameParser.DimensionsPattern().Match(parts[^1]);
		string sizeName = string.Join('_', parts[1..^1]);

		if (!dimensions.Success)
		{
			return null;
		}

		// Decimal arithmetic keeps exact values such as 4.125in = 104.775mm, so rounding gives the same result on
		// every runtime; double rounding of 104.77499999... differs between .NET 10 and .NET 11
		decimal width = decimal.Parse(dimensions.Groups["width"].Value, CultureInfo.InvariantCulture);
		decimal height = decimal.Parse(dimensions.Groups["height"].Value, CultureInfo.InvariantCulture);
		string unit = dimensions.Groups["unit"].Value;
		decimal scale = unit == "in" ? PwgMediaNameParser.MillimetersPerInch : 1m;
		decimal widthMillimetres = Math.Round(width * scale, 2, MidpointRounding.AwayFromZero);
		decimal heightMillimetres = Math.Round(height * scale, 2, MidpointRounding.AwayFromZero);

		// A name can give a size no paper has, such as 0x0mm, which MediaSize refuses: it isn't a size, as a name
		// without dimensions isn't
		if (!MediaSize.IsSide((double)widthMillimetres) || !MediaSize.IsSide((double)heightMillimetres))
		{
			return null;
		}

		MediaSize size = new MediaSize
		{
			Name              = name,
			DisplayName       = PwgMediaNameParser.ToDisplayName(parts[0], sizeName, width, height, unit),
			WidthMillimeters  = (double)widthMillimetres,
			HeightMillimeters = (double)heightMillimetres
		};

		return (size, sizeName);
	}

	/// <summary>
	/// Makes a name to show people: "A4", "Letter", "Number 10", "B5 (JIS)"; or the dimensions for custom sizes.
	/// </summary>
	/// <param name="mediaClass">The class part of the name.</param>
	/// <param name="sizeName">The size-name part.</param>
	/// <param name="width">The width, in <paramref name="unit"/>.</param>
	/// <param name="height">The height, in <paramref name="unit"/>.</param>
	/// <param name="unit">The unit, <c>in</c> or <c>mm</c>.</param>
	/// <returns>The display name.</returns>
	private static string ToDisplayName(string mediaClass, string sizeName, decimal width, decimal height, string unit)
	{
		if (mediaClass == PwgMediaNameParser.CustomClass)
		{
			return string.Format(CultureInfo.InvariantCulture, "{0} × {1} {2}", width, height, unit);
		}

		// Dimensions stay as they are ("4x6"), short words are codes ("a4", "dl", "edp"), longer ones are words
		IEnumerable<string> words = sizeName
			.Split('-', '_')
			.Where(word => word.Length > 0)
			.Select(word => char.IsAsciiDigit(word[0])
				? word
				: word.Length <= 3
					? word.ToUpperInvariant()
					: char.ToUpperInvariant(word[0]) + word[1..]);

		string displayName = string.Join(' ', words);

		// JIS and ISO B sizes differ, so say which
		return mediaClass == "jis" ? displayName + " (JIS)" : displayName;
	}

	/// <summary>
	/// Matches the dimensions part, such as <c>210x297mm</c> or <c>8.5x11in</c>.
	/// </summary>
	/// <returns>The pattern.</returns>
	/// <remarks>
	/// The names may come from a printer. Up to six digits each side of the point covers any real medium, and keeps
	/// a name such as <c>custom_x_99999999999999999999999999999x1mm</c> from overflowing decimal, which skips it
	/// like any other name that isn't understood. The digits are ASCII only: <c>\d</c> would match any script's, such
	/// as <c>٢١٠</c>, which <see cref="decimal.Parse(string, IFormatProvider)"/> then refuses.
	/// </remarks>
	[GeneratedRegex(@"^(?<width>[0-9]{1,6}(\.[0-9]{1,6})?)x(?<height>[0-9]{1,6}(\.[0-9]{1,6})?)(?<unit>in|mm)$", RegexOptions.CultureInvariant)]
	private static partial Regex DimensionsPattern();
}
