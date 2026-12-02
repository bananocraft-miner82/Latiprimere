using Latiprimere.Demo.Presentation;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// What a printer's tabs use besides the printer: fetching its picture, opening its web pages, and copying text.
/// </summary>
/// <param name="IconLoader">Fetches the printer's picture.</param>
/// <param name="LinkOpener">Opens its web pages.</param>
/// <param name="Clipboard">Copies its ID, and its Windows documents.</param>
internal sealed record PrinterViewServices(IIconLoader IconLoader, ILinkOpener LinkOpener, IClipboardWriter Clipboard);
