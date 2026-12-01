namespace Latiprimere.Windows.Spooler;

/// <summary>
/// A consumable a driver reports through bidirectional communication's <c>\Printer.Consumables</c> schema
/// (ADR 0066), such as <c>\Printer.Consumables.Black:Level</c>.
/// </summary>
internal sealed record WindowsConsumableRecord
{
	/// <summary>Gets the consumable's name in the schema, such as <c>Black</c>.</summary>
	public required string Name { get; init; }

	/// <summary>Gets its <c>Type</c>, such as <c>Ink</c> or <c>Toner</c>, or <see langword="null"/>.</summary>
	public string? Type { get; init; }

	/// <summary>Gets its <c>Level</c>, in percent, or <see langword="null"/>.</summary>
	public int? Level { get; init; }

	/// <summary>Gets its <c>Color</c>, such as <c>Black</c>, or <c>Color</c> for a tri-colour cartridge, or
	/// <see langword="null"/>.</summary>
	public string? Color { get; init; }

	/// <summary>Gets its <c>Installed</c> value, or <see langword="null"/> when the driver doesn't say.</summary>
	public bool? IsInstalled { get; init; }
}
