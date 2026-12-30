using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// What a PDF saved with the print settings chosen is made with, as the preview is (ADR 0098, D2).
/// </summary>
/// <param name="Preview">Lays the pages out.</param>
/// <param name="Options">The settings.</param>
/// <param name="Capabilities">What the printer can do, with where it can print on the paper if it says so.</param>
internal sealed record PdfPrintSettings(PrintPreview Preview, PrintOptions Options, PrinterCapabilities Capabilities);
