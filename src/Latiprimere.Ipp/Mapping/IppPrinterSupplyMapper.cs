using System.Globalization;
using System.Text;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Reads a printer's supplies from <c>printer-supply</c> (PWG 5100.13), or CUPS's <c>marker-*</c> attributes when it
/// gives no <c>printer-supply</c> (ADR 0066). A supply that can't be read is left out, never a failure.
/// </summary>
internal static class IppPrinterSupplyMapper
{
	/// <summary>The PWG's supplies, one <c>key=value;</c> list each.</summary>
	internal const string PrinterSupply = "printer-supply";

	/// <summary>Each of <see cref="PrinterSupply"/>'s names, in the same order.</summary>
	internal const string PrinterSupplyDescription = "printer-supply-description";

	/// <summary>CUPS's names for its markers.</summary>
	internal const string MarkerNames = "marker-names";

	/// <summary>CUPS's types for its markers, such as <c>toner</c>.</summary>
	internal const string MarkerTypes = "marker-types";

	/// <summary>CUPS's colours for its markers, as <c>#RRGGBB</c>, several together, or <c>none</c>.</summary>
	internal const string MarkerColors = "marker-colors";

	/// <summary>CUPS's levels for its markers, in percent.</summary>
	internal const string MarkerLevels = "marker-levels";

	/// <summary>The attributes supplies are read from.</summary>
	internal static readonly string[] Attributes =
	[
		IppPrinterSupplyMapper.PrinterSupply,
		IppPrinterSupplyMapper.PrinterSupplyDescription,
		IppPrinterSupplyMapper.MarkerNames,
		IppPrinterSupplyMapper.MarkerTypes,
		IppPrinterSupplyMapper.MarkerColors,
		IppPrinterSupplyMapper.MarkerLevels,
	];

	private const string OtherType = "other";              // A supply whose type isn't given
	private const string WastePrefix = "waste-";           // Types of supplies that fill as the printer works
	private const string Receptacle = "receptacleThatIsFilled"; // printer-supply's class for those

	// printer-supply's colorant names that have a usual colour; others are left without one
	private static readonly Dictionary<string, string> ColorantColors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["black"]   = "#000000",
		["cyan"]    = "#00FFFF",
		["magenta"] = "#FF00FF",
		["yellow"]  = "#FFFF00",
	};

	/// <summary>
	/// Reads the supplies.
	/// </summary>
	/// <param name="byName">The printer's top-level attributes, by name.</param>
	/// <returns>The supplies, from <c>printer-supply</c> when it gives any, else from <c>marker-*</c>.</returns>
	internal static IReadOnlyList<PrinterSupply> ReadSupplies(Dictionary<string, List<IppAttribute>> byName)
	{
		ArgumentNullException.ThrowIfNull(byName);

		List<PrinterSupply> supplies = IppPrinterSupplyMapper.ReadPrinterSupply(byName);

		return supplies.Count > 0 ? supplies : IppPrinterSupplyMapper.ReadMarkers(byName);
	}

	/// <summary>
	/// Writes a Printer MIB supply type, such as <c>wasteToner</c>, as an IPP keyword, <c>waste-toner</c>.
	/// </summary>
	/// <param name="type">The type, or <see langword="null"/>.</param>
	/// <returns>The keyword, or <c>other</c> when none is given or it is <c>unknown</c>.</returns>
	internal static string ToKeyword(string? type)
	{
		if (string.IsNullOrWhiteSpace(type))
		{
			return IppPrinterSupplyMapper.OtherType;
		}

		StringBuilder keyword = new StringBuilder();

		foreach (char character in type.Trim())
		{
			if (char.IsUpper(character) && keyword.Length > 0 && keyword[^1] != '-')
			{
				keyword.Append('-');
			}

			keyword.Append(char.ToLowerInvariant(character));
		}

		string written = keyword.ToString();

		return written == "unknown" ? IppPrinterSupplyMapper.OtherType : written;
	}

	/// <summary>
	/// Reads <c>printer-supply</c> and <c>printer-supply-description</c>.
	/// </summary>
	/// <param name="byName">The printer's attributes, by name.</param>
	/// <returns>The supplies that could be read.</returns>
	private static List<PrinterSupply> ReadPrinterSupply(Dictionary<string, List<IppAttribute>> byName)
	{
		List<string?> entries = IppPrinterSupplyMapper.ReadTexts(byName, IppPrinterSupplyMapper.PrinterSupply);
		List<string?> descriptions = IppPrinterSupplyMapper.ReadTexts(byName, IppPrinterSupplyMapper.PrinterSupplyDescription);
		List<PrinterSupply> supplies = [];

		for (int index = 0; index < entries.Count; index++)
		{
			Dictionary<string, string>? fields = IppPrinterSupplyMapper.ParseFields(entries[index]);

			if (fields is null)
			{
				continue;
			}

			string type = IppPrinterSupplyMapper.ToKeyword(fields.GetValueOrDefault("type"));
			string? description = index < descriptions.Count ? descriptions[index]?.Trim() : null;
			bool isReceptacle = fields.TryGetValue("class", out string? supplyClass)
				? string.Equals(supplyClass, IppPrinterSupplyMapper.Receptacle, StringComparison.OrdinalIgnoreCase)
				: type.StartsWith(IppPrinterSupplyMapper.WastePrefix, StringComparison.Ordinal);

			supplies.Add
			(
				new PrinterSupply
				{
					Name         = string.IsNullOrEmpty(description) ? type : description,
					Type         = type,
					Level        = IppPrinterSupplyMapper.ToPercent(fields),
					IsReceptacle = isReceptacle,
					Colors       = fields.TryGetValue("colorantname", out string? colorant)
								   && IppPrinterSupplyMapper.ColorantColors.TryGetValue(colorant, out string? color)
						? [color]
						: []
				}
			);
		}

		return supplies;
	}

	/// <summary>
	/// Reads CUPS's <c>marker-*</c> attributes, parallel lists of one value for each marker.
	/// </summary>
	/// <param name="byName">The printer's attributes, by name.</param>
	/// <returns>The supplies.</returns>
	private static List<PrinterSupply> ReadMarkers(Dictionary<string, List<IppAttribute>> byName)
	{
		List<string?> names = IppPrinterSupplyMapper.ReadTexts(byName, IppPrinterSupplyMapper.MarkerNames);
		List<string?> types = IppPrinterSupplyMapper.ReadTexts(byName, IppPrinterSupplyMapper.MarkerTypes);
		List<string?> colors = IppPrinterSupplyMapper.ReadTexts(byName, IppPrinterSupplyMapper.MarkerColors);
		List<int?> levels = byName.TryGetValue(IppPrinterSupplyMapper.MarkerLevels, out List<IppAttribute>? levelValues)
			? levelValues.Select(attribute => attribute.Value is int level ? (int?)level : null).ToList()
			: [];
		int count = names.Count > 0 ? names.Count : types.Count;
		List<PrinterSupply> supplies = [];

		for (int index = 0; index < count; index++)
		{
			string type = IppPrinterSupplyMapper.ToKeyword(index < types.Count ? types[index] : null);
			string? name = index < names.Count ? names[index]?.Trim() : null;
			int? level = index < levels.Count ? levels[index] : null;

			supplies.Add
			(
				new PrinterSupply
				{
					Name         = string.IsNullOrEmpty(name) ? type : name,
					Type         = type,
					Level        = level is >= 0 ? Math.Min(level.Value, 100) : null,
					IsReceptacle = type.StartsWith(IppPrinterSupplyMapper.WastePrefix, StringComparison.Ordinal),
					Colors       = IppPrinterSupplyMapper.ParseColors(index < colors.Count ? colors[index] : null)
				}
			);
		}

		return supplies;
	}

	/// <summary>
	/// Splits a <c>printer-supply</c> value into its fields.
	/// </summary>
	/// <param name="entry">The value, such as <c>index=1;type=toner;level=75;</c>.</param>
	/// <returns>The fields, keys in lower case; or <see langword="null"/> when it has none, or neither a type nor a
	/// level.</returns>
	private static Dictionary<string, string>? ParseFields(string? entry)
	{
		if (string.IsNullOrWhiteSpace(entry))
		{
			return null;
		}

		Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.Ordinal);

		foreach (string part in entry.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			int equals = part.IndexOf('=', StringComparison.Ordinal);

			if (equals > 0)
			{
				fields[part[..equals].Trim().ToLowerInvariant()] = part[(equals + 1)..].Trim();
			}
		}

		return fields.ContainsKey("type") || fields.ContainsKey("level") ? fields : null;
	}

	/// <summary>
	/// Gives a <c>printer-supply</c> level in percent: out of its capacity, or as it is when its unit is percent and
	/// no capacity is given.
	/// </summary>
	/// <param name="fields">The supply's fields.</param>
	/// <returns>The level, 0 to 100, or <see langword="null"/> when it is unknown, or only "some remaining".</returns>
	private static int? ToPercent(Dictionary<string, string> fields)
	{
		int? level = IppPrinterSupplyMapper.ParseInteger(fields.GetValueOrDefault("level"));
		int? capacity = IppPrinterSupplyMapper.ParseInteger(fields.GetValueOrDefault("maxcapacity"));

		if (level is not >= 0)
		{
			return null;
		}

		if (capacity is > 0)
		{
			return (int)Math.Clamp(Math.Round(level.Value * 100.0 / capacity.Value, MidpointRounding.AwayFromZero), 0, 100);
		}

		return string.Equals(fields.GetValueOrDefault("unit"), "percent", StringComparison.OrdinalIgnoreCase)
			? Math.Min(level.Value, 100)
			: null;
	}

	/// <summary>
	/// Splits a <c>marker-colors</c> value, such as <c>#00FFFF#FF00FF#FFFF00</c>, into its colours.
	/// </summary>
	/// <param name="value">The value, or <see langword="null"/>.</param>
	/// <returns>Each colour as <c>#RRGGBB</c>, upper case; none for <c>none</c> or anything else.</returns>
	private static string[] ParseColors(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return [];
		}

		return value
			.Split('#', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Where(hex => hex.Length == 6 && hex.All(char.IsAsciiHexDigit))
			.Select(hex => "#" + hex.ToUpperInvariant())
			.ToArray();
	}

	/// <summary>
	/// Reads a whole number.
	/// </summary>
	/// <param name="text">The text, or <see langword="null"/>.</param>
	/// <returns>The number, or <see langword="null"/>.</returns>
	private static int? ParseInteger(string? text)
	{
		return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ? value : null;
	}

	/// <summary>
	/// Reads an attribute's values as text: text, names, keywords and octet strings, which SharpIppNext reads as
	/// <see cref="OctetString"/>.
	/// </summary>
	/// <param name="byName">The printer's attributes, by name.</param>
	/// <param name="name">The attribute.</param>
	/// <returns>Its values, in order, <see langword="null"/> for one that isn't text.</returns>
	private static List<string?> ReadTexts(Dictionary<string, List<IppAttribute>> byName, string name)
	{
		if (!byName.TryGetValue(name, out List<IppAttribute>? values))
		{
			return [];
		}

		return values
			.Select
			(
				attribute => attribute.Value switch
				{
					string text                        => text,
					StringWithLanguage text            => text.Value,
					OctetString { Value: byte[] data } => Encoding.UTF8.GetString(data),
					byte[] octets                      => Encoding.UTF8.GetString(octets),
					_                                  => (string?)null,
				}
			)
			.ToList();
	}
}
