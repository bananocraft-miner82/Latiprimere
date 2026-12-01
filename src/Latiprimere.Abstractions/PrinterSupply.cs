namespace Latiprimere;

/// <summary>
/// A printer's supply, such as a toner cartridge, an ink tank or a waste tank, and how full it is, as the printer
/// reports it.
/// </summary>
/// <remarks>
/// Two supplies are equal when every property is, their colours compared in order.
/// </remarks>
public sealed record PrinterSupply
{
	/// <summary>
	/// Gets the printer's name for the supply, such as "Black Cartridge", or its <see cref="Type"/> when the printer
	/// gives no name.
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets what the supply is, as an IPP keyword, such as <c>toner</c>, <c>ink</c>, <c>ink-cartridge</c>,
	/// <c>toner-cartridge</c>, <c>waste-toner</c>, <c>waste-ink</c>, <c>opc</c>, <c>fuser</c> or <c>staples</c>; or
	/// <c>other</c> when the printer doesn't say.
	/// </summary>
	/// <remarks>
	/// The keywords are the Printer MIB's supply types (RFC 3805), written with hyphens as CUPS writes them. Printers
	/// may give their own, so compare with the ones that matter and treat the rest as <c>other</c>.
	/// </remarks>
	public required string Type { get; init; }

	/// <summary>
	/// Gets how full the supply is, in percent, from 0 to 100; or <see langword="null"/> when the printer doesn't
	/// know, or knows only that some remains.
	/// </summary>
	/// <remarks>
	/// For a receptacle, such as a waste tank, a high level means it needs emptying; see
	/// <see cref="IsReceptacle"/>.
	/// </remarks>
	public int? Level { get; init; }

	/// <summary>
	/// Gets a value indicating whether the supply fills as the printer works, such as a waste toner or ink tank, rather
	/// than being used up.
	/// </summary>
	public bool IsReceptacle { get; init; }

	/// <summary>
	/// Gets the supply's colours, as <c>#RRGGBB</c>, such as <c>#000000</c> for black; several for a cartridge that
	/// holds more than one colour, and none when it has no colour or the printer doesn't say.
	/// </summary>
	public IReadOnlyList<string> Colors { get; init; } = Array.Empty<string>();

	/// <summary>
	/// Checks whether another supply has the same name, type, level, receptacle flag and colours, in the same order.
	/// </summary>
	/// <param name="other">The other supply.</param>
	/// <returns>Whether they are equal.</returns>
	public bool Equals(PrinterSupply? other)
	{
		return other is not null
			&& this.Name == other.Name
			&& this.Type == other.Type
			&& this.Level == other.Level
			&& this.IsReceptacle == other.IsReceptacle
			&& this.Colors.SequenceEqual(other.Colors, StringComparer.Ordinal);
	}

	/// <summary>
	/// Gets a hash code from the supply's name, type, level and receptacle flag.
	/// </summary>
	/// <returns>The hash code.</returns>
	public override int GetHashCode()
	{
		return HashCode.Combine(this.Name, this.Type, this.Level, this.IsReceptacle);
	}
}
