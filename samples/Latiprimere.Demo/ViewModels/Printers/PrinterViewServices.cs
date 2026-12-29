using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// What a printer's tabs use besides the printer.
/// </summary>
/// <param name="IconLoader">Fetches the printer's picture.</param>
/// <param name="LinkOpener">Opens its web pages.</param>
/// <param name="Clipboard">Copies its ID, and its Windows documents.</param>
/// <param name="FileDialogs">Asks for a file to print, or to print to.</param>
/// <param name="Jobs">The jobs printed in this session, which the Print tab adds to.</param>
/// <param name="PrintServices">Latiprimere as built from the settings, for the preview's PDF rasteriser.</param>
/// <param name="Settings">The settings, for the Status tab's poll interval.</param>
internal sealed record PrinterViewServices(
	IIconLoader IconLoader,
	ILinkOpener LinkOpener,
	IClipboardWriter Clipboard,
	IFileDialogs FileDialogs,
	ISessionJobs Jobs,
	IPrintServices PrintServices,
	ICurrentSettings Settings)
{
	/// <summary>Gets the hand-off from the Designer page, whose template a Print tab opens, or <see langword="null"/>.</summary>
	public DesignHandoff? Handoff { get; init; }

	/// <summary>
	/// Gets the outbox a Print tab can queue jobs in, for a printer that is off; <see langword="null"/> without one.
	/// </summary>
	public IDemoOutbox? Outbox { get; init; }

	/// <summary>Gets Latiprimere's print dialog, which a Print tab can print with; <see langword="null"/> without one.</summary>
	public IPrintDialogs? PrintDialogs { get; init; }
}
