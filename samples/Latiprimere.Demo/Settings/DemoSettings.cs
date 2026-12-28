namespace Latiprimere.Demo.Settings;

/// <summary>
/// Everything the demo remembers between runs, saved as JSON in the user's application data folder. Passwords are
/// never part of it (ADR 0068, D5).
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains. Treat the settings
/// as unchanging all the same, and change them with <c>with</c>.
/// </remarks>
internal sealed record DemoSettings
{
	/// <summary>The version of the settings' shape this build writes, for a later build to read older files by.</summary>
	public const int CurrentVersion = 1;

	/// <summary>Gets or sets the version of the settings' shape the file was written in.</summary>
	public int Version { get; set; } = DemoSettings.CurrentVersion;

	/// <summary>Gets or sets which print systems the demo registers.</summary>
	public PrintSystemSettings PrintSystems { get; set; } = new PrintSystemSettings();

	/// <summary>Gets or sets the options for CUPS.</summary>
	public CupsSettings Cups { get; set; } = new CupsSettings();

	/// <summary>Gets or sets the options for the Windows spooler.</summary>
	public WindowsSettings Windows { get; set; } = new WindowsSettings();

	/// <summary>Gets or sets the options for network printers.</summary>
	public IppSettings Ipp { get; set; } = new IppSettings();

	/// <summary>Gets or sets the options for printers on port 9100.</summary>
	public AppSocketSettings AppSocket { get; set; } = new AppSocketSettings();

	/// <summary>Gets or sets the options for PDFium.</summary>
	public PdfiumSettings Pdfium { get; set; } = new PdfiumSettings();

	/// <summary>Gets or sets the options for scanning.</summary>
	public ScanningSettings Scanning { get; set; } = new ScanningSettings();

	/// <summary>
	/// Gets or sets how often the Status tab reads a printer whose print system can't say when its status changes.
	/// </summary>
	public TimeSpan StatusPollInterval { get; set; } = PrinterExtensions.DefaultPollInterval;

	/// <summary>Gets or sets the ID of the printer chosen last on the Printers page, to choose it again.</summary>
	public string? LastPrinterId { get; set; }

	/// <summary>Gets or sets the jobs the Jobs page lists, newest first, at most <c>JobsPageViewModel.MaxRememberedJobs</c>.</summary>
	public IReadOnlyList<RememberedJob> RecentJobs { get; set; } = [];
}
