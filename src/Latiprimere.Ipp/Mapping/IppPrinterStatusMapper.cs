using SharpIpp.Protocol.Models;
using IppPrinterState = SharpIpp.Protocol.Models.PrinterState;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Maps a printer's IPP state and supply attributes to a <see cref="PrinterStatus"/> (ADR 0049, ADR 0066). Read
/// from the raw attributes, as SharpIppNext doesn't model the supplies.
/// </summary>
internal static class IppPrinterStatusMapper
{
	/// <summary>The printer's reasons for its state.</summary>
	internal const string PrinterStateReasons = "printer-state-reasons";

	/// <summary>Whether the printer takes jobs.</summary>
	internal const string PrinterIsAcceptingJobs = "printer-is-accepting-jobs";

	/// <summary>The attributes a printer's status needs: its state, and its supplies.</summary>
	internal static readonly string[] Attributes =
	[
		IppRequestedAttributes.PrinterState,
		IppRequestedAttributes.PrinterStateMessage,
		IppPrinterStatusMapper.PrinterStateReasons,
		IppPrinterStatusMapper.PrinterIsAcceptingJobs,
		.. IppPrinterSupplyMapper.Attributes,
	];

	/// <summary>
	/// Maps a printer's attributes to its status.
	/// </summary>
	/// <param name="attributes">The printer's attributes, as Get-Printer-Attributes answered them.</param>
	/// <param name="printerId">The printer's identifier.</param>
	/// <param name="timestamp">When they were read.</param>
	/// <returns>The status: its reasons without <c>none</c>, in the order given, each once, and its supplies.</returns>
	public static PrinterStatus ToPrinterStatus(IReadOnlyList<IppAttribute> attributes, string printerId, DateTimeOffset timestamp)
	{
		ArgumentNullException.ThrowIfNull(attributes);

		Dictionary<string, List<IppAttribute>> byName = IppVendorOptionMapper.GroupTopLevel(attributes);
		object? state = IppPrinterStatusMapper.ReadFirst(byName, IppRequestedAttributes.PrinterState);
		string? message = IppPrinterStatusMapper.ReadFirst(byName, IppRequestedAttributes.PrinterStateMessage) switch
		{
			string text             => text,
			StringWithLanguage text => text.Value,
			_                       => null,
		};

		return new PrinterStatus
		{
			PrinterId       = printerId,
			State           = IppPrinterInfoMapper.ToPrinterState(state is int value ? (IppPrinterState)value : null),
			StateMessage    = string.IsNullOrWhiteSpace(message) ? null : message,
			StateReasons    = IppPrinterStatusMapper.ReadReasons(byName),
			IsAcceptingJobs = IppPrinterStatusMapper.ReadFirst(byName, IppPrinterStatusMapper.PrinterIsAcceptingJobs) as bool?,
			Supplies        = IppPrinterSupplyMapper.ReadSupplies(byName),
			Timestamp       = timestamp
		};
	}

	/// <summary>
	/// Reads an attribute's first value.
	/// </summary>
	/// <param name="byName">The printer's attributes, by name.</param>
	/// <param name="name">The attribute.</param>
	/// <returns>The value, or <see langword="null"/> when it isn't given.</returns>
	private static object? ReadFirst(Dictionary<string, List<IppAttribute>> byName, string name)
	{
		return byName.TryGetValue(name, out List<IppAttribute>? values) && values.Count > 0 ? values[0].Value : null;
	}

	/// <summary>
	/// Reads <c>printer-state-reasons</c>.
	/// </summary>
	/// <param name="byName">The printer's attributes, by name.</param>
	/// <returns>The keywords, lower case, without <c>none</c>, each once.</returns>
	private static string[] ReadReasons(Dictionary<string, List<IppAttribute>> byName)
	{
		if (!byName.TryGetValue(IppPrinterStatusMapper.PrinterStateReasons, out List<IppAttribute>? reasons))
		{
			return [];
		}

		return reasons
			.Select(reason => (reason.Value as string)?.Trim().ToLowerInvariant())
			.OfType<string>()
			.Where(keyword => keyword.Length > 0 && keyword != "none")
			.Distinct(StringComparer.Ordinal)
			.ToArray();
	}
}
