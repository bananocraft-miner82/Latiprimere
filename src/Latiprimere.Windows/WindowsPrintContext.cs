using Latiprimere.Rendering;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Spooler;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Windows;

/// <summary>
/// The services shared by the Windows print system and its printers and jobs.
/// </summary>
internal sealed record WindowsPrintContext
{
	/// <summary>Gets the spooler.</summary>
	public required IWinSpool Spool { get; init; }

	/// <summary>Gets the GDI printer used for PDF documents.</summary>
	public required IGdiPrinter Gdi { get; init; }

	/// <summary>Gets the PDF rasteriser, or <see langword="null"/> if none is registered, in which case PDF is not
	/// supported.</summary>
	public IPdfRasterizer? PdfRasterizer { get; init; }

	/// <summary>Gets the clock used to timestamp job statuses.</summary>
	public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

	/// <summary>Gets the paper to lay a document out on when neither the job nor the driver gives one: the one usual in this
	/// computer's country.</summary>
	public MediaSize UsualPaper { get; init; } = Latiprimere.UsualPaper.GetForThisComputer();

	/// <summary>Gets where to log what the caller isn't told, such as a driver's Print Capabilities that couldn't
	/// be read.</summary>
	public ILogger Logger { get; init; } = NullLogger.Instance;

	/// <summary>
	/// Gets a value indicating whether a printer name may name any printer, not only a listed one, when it has a
	/// backslash or a comma (<see cref="WindowsOptions.AllowAnyPrinterName"/>).
	/// </summary>
	public bool AllowsAnyPrinterName { get; init; }

	/// <summary>
	/// Gets the route for PDF jobs straight to IPP printers (<see cref="WindowsOptions.PrintPdfOverIpp"/>), or
	/// <see langword="null"/> when it is off.
	/// </summary>
	public WindowsIppRoute? IppRoute { get; init; }

	/// <summary>Gets which setting the driver is sent when a job sets both quality and resolution (ADR 0083).</summary>
	public WindowsQualityWithResolution QualityWithResolution { get; init; } = WindowsQualityWithResolution.Resolution;
}
