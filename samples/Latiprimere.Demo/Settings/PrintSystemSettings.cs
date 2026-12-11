namespace Latiprimere.Demo.Settings;

/// <summary>
/// Which of Latiprimere's print systems the demo registers. Each is on by default; one that can't work on this
/// machine, such as the Windows spooler on Linux, is skipped by the catalog, which the Printers page shows.
/// </summary>
/// <remarks>
/// The properties have setters, not <c>init</c>: the source-generated JSON reader gives an <c>init</c> property that is
/// missing from the file its type's default, <see langword="false"/>, not the value it starts with here. Treat the
/// settings as unchanging all the same, and change them with <c>with</c>.
/// </remarks>
internal sealed record PrintSystemSettings
{
	/// <summary>Gets or sets a value indicating whether CUPS is used, on Linux and macOS.</summary>
	public bool UseCups { get; set; } = true;

	/// <summary>Gets or sets a value indicating whether the Windows spooler is used.</summary>
	public bool UseWindows { get; set; } = true;

	/// <summary>Gets or sets a value indicating whether network printers are reached directly over IPP.</summary>
	public bool UseIpp { get; set; } = true;

	/// <summary>Gets or sets a value indicating whether printers on port 9100 are reached over AppSocket.</summary>
	public bool UseAppSocket { get; set; } = true;

	/// <summary>Gets or sets a value indicating whether PDFium renders PDFs, for printers and previews that need pixels.</summary>
	public bool UsePdfium { get; set; } = true;
}
