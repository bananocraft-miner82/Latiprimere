using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia.Previewing;

/// <summary>
/// What a preview is to show.
/// </summary>
/// <param name="Preview">Draws the pages.</param>
/// <param name="Source">The document.</param>
/// <param name="Printer">What the printer it is for says about itself, or <see langword="null"/> for none.</param>
/// <param name="Options">The job's options.</param>
internal sealed record PreviewRequest(PrintPreview Preview, PrintSource Source, PrinterFacts? Printer, PrintOptions Options);
