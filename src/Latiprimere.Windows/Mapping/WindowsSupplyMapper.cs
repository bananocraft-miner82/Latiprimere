using Latiprimere.Ipp.Mapping;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows.Mapping;

/// <summary>
/// Maps the consumables a driver reports through bidirectional communication to supplies (ADR 0066).
/// </summary>
internal static class WindowsSupplyMapper
{
	private const string WastePrefix = "waste"; // Types of supplies that fill as the printer works, such as WasteInk

	// The bidi schema's colour names that have a usual colour; "Color" is a cartridge of all three, as CUPS gives one
	private static readonly Dictionary<string, string[]> ColorsByName = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["Black"]   = ["#000000"],
		["Cyan"]    = ["#00FFFF"],
		["Magenta"] = ["#FF00FF"],
		["Yellow"]  = ["#FFFF00"],
		["Color"]   = ["#00FFFF", "#FF00FF", "#FFFF00"],
	};

	/// <summary>
	/// Maps the consumables.
	/// </summary>
	/// <param name="consumables">The consumables, as the driver reports them.</param>
	/// <returns>The supplies, without those the driver says aren't installed.</returns>
	internal static IReadOnlyList<PrinterSupply> ToSupplies(IReadOnlyList<WindowsConsumableRecord> consumables)
	{
		ArgumentNullException.ThrowIfNull(consumables);

		return consumables
			.Where(consumable => consumable.IsInstalled != false)
			.Select(WindowsSupplyMapper.ToSupply)
			.ToList();
	}

	/// <summary>
	/// Maps one consumable.
	/// </summary>
	/// <param name="consumable">The consumable.</param>
	/// <returns>The supply: named as the driver names it, its type as an IPP keyword.</returns>
	private static PrinterSupply ToSupply(WindowsConsumableRecord consumable)
	{
		string type = IppPrinterSupplyMapper.ToKeyword(consumable.Type);

		return new PrinterSupply
		{
			Name         = consumable.Name,
			Type         = type,
			Level        = consumable.Level is >= 0 ? Math.Min(consumable.Level.Value, 100) : null,
			IsReceptacle = type.StartsWith(WindowsSupplyMapper.WastePrefix, StringComparison.Ordinal),
			Colors       = consumable.Color is not null && WindowsSupplyMapper.ColorsByName.TryGetValue(consumable.Color.Trim(), out string[]? colors)
				? colors
				: []
		};
	}
}
