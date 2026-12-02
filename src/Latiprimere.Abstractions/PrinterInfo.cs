namespace Latiprimere;

/// <summary>
/// Describes a printer known to a print system.
/// </summary>
public sealed record PrinterInfo
{
	/// <summary>
	/// Gets the identifier used to look up the printer. Unique within the printer catalog.
	/// </summary>
	/// <remarks>
	/// Treat it as opaque: store it and pass it to <see cref="IPrinterCatalog.GetPrinterAsync"/> later, even after a
	/// restart, but don't parse it. It stays the same for as long as the printer keeps its name in its print system.
	/// A network printer found by discovery is identified by its announced name, so renaming it changes its
	/// identifier; configure it by URI where an identifier must never change. To know which print system the printer
	/// belongs to, read <see cref="PrintSystemName"/>, not the identifier.
	/// </remarks>
	public required string Id { get; init; }

	/// <summary>
	/// Gets the printer's display name.
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets the printer's description, if the print system provides one.
	/// </summary>
	public string? Description { get; init; }

	/// <summary>
	/// Gets the printer's location, if the print system provides one.
	/// </summary>
	public string? Location { get; init; }

	/// <summary>
	/// Gets the printer's make and model, if the print system provides it.
	/// </summary>
	public string? MakeAndModel { get; init; }

	/// <summary>
	/// Gets the printer's state when this information was read.
	/// </summary>
	public PrinterState State { get; init; } = PrinterState.Unknown;

	/// <summary>
	/// Gets a value indicating whether this is the default printer of its print system.
	/// </summary>
	public bool IsDefault { get; init; }

	/// <summary>
	/// Gets the name of the print system the printer belongs to, such as "CUPS", "Windows" or "IPP", as
	/// <see cref="IPrintSystem.Name"/> gives it; or <see langword="null"/> when the printer didn't come from the
	/// <see cref="IPrinterCatalog"/>.
	/// </summary>
	/// <remarks>
	/// The catalog sets it on every printer it gives, in listings and on the printers it looks up, so printers can be
	/// grouped by where they come from. It is the name <see cref="SkippedPrintSystem.PrintSystemName"/> gives, so the
	/// printers a skipped print system leaves out can be told. The same printer reached two ways, such as a Windows
	/// queue and the network printer behind it, has a different name for each.
	/// </remarks>
	public string? PrintSystemName { get; init; }
}
