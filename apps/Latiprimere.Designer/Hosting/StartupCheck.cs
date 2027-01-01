using System.Globalization;
using Avalonia.Controls;
using Avalonia.Threading;
using Latiprimere.Designer.Resources;
using Latiprimere.Designer.Starters;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Documents;
using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Designer.Hosting;

/// <summary>
/// The start-up check (ADR 0081, D13), run with <c>--startup-check</c> by CI on each published build, as the demo's
/// is: it opens a template with placeholders and a repeated table, shows it designed and filled, writes both as PDF,
/// opens each example New offers, lays a page out anew and draws it with PDFium, and opens the print dialog and closes it, then exits with 0,
/// or with 1 and why.
/// </summary>
/// <param name="output">Where each step done is written.</param>
/// <param name="error">Where a failure is written.</param>
internal sealed class StartupCheck(TextWriter output, TextWriter error)
{
	/// <summary>The command-line switch that asks for it.</summary>
	public const string Switch = "--startup-check";

	/// <summary>Exceptions that reached the UI thread unhandled.</summary>
	private readonly List<Exception> unhandled = [];

	/// <summary>Gets the longest the check takes before it fails.</summary>
	public static TimeSpan TimeLimit { get; } = TimeSpan.FromMinutes(2);

	/// <summary>Gets how long the canvas is given to draw what's shown.</summary>
	public static TimeSpan DrawWait { get; } = TimeSpan.FromSeconds(2);

	/// <summary>
	/// Gets a value indicating whether the command line asks for the check.
	/// </summary>
	/// <param name="args">The command line.</param>
	/// <returns>Whether it does.</returns>
	public static bool IsRequested(IReadOnlyList<string> args)
	{
		ArgumentNullException.ThrowIfNull(args);

		return args.Contains(StartupCheck.Switch, StringComparer.Ordinal);
	}

	/// <summary>
	/// Makes the template the check opens: placeholders in text, a barcode and a table whose row repeats.
	/// </summary>
	/// <returns>The template.</returns>
	public static DocumentTemplate SampleTemplate()
	{
		return DocumentTemplate.Create(PageSettings.For(MediaSize.A4), document =>
		{
			document.Information(title: "Start-up check", author: "Latiprimere Designer");
			document.Header(header => header.Text("Latiprimere Designer", TextStyle.Default.WithSize(16).Bold()));
			document.Content(content =>
			{
				content.Text(text => text.Span("Order ").Value(Placeholder.For("Number")));
				content.Barcode(BarcodeKind.Code128, Placeholder.For("Number"), Length.FromMillimeters(12));
				content.Table(table =>
				{
					table.Columns(columns => columns.Relative().Auto());
					table.Header("Product", "Quantity");
					table.RowsFor("Lines", row => row.Cells(Placeholder.For("Product"), Placeholder.For("Quantity")));
				});
			});
		});
	}

	/// <summary>
	/// Records an exception that reached the UI thread unhandled, which fails the check.
	/// </summary>
	/// <param name="exception">The exception.</param>
	public void RecordUnhandled(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		this.unhandled.Add(exception);
	}

	/// <summary>
	/// Runs the check on the shown window.
	/// </summary>
	/// <param name="window">The main window.</param>
	/// <param name="makePrintDialog">Makes the print dialog.</param>
	/// <param name="cancellationToken">Ends it at the time limit.</param>
	/// <returns>The exit code: 0 if every step passed.</returns>
	public async Task<int> RunAsync(MainWindow window, Func<PrintDialog> makePrintDialog, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(window);
		ArgumentNullException.ThrowIfNull(makePrintDialog);

		DocumentDesigner designer = window.DesignerControl;

		try
		{
			designer.Open(StartupCheck.SampleTemplate());
			await this.StepAsync(AppStrings.StartupCheckOpened, cancellationToken);

			designer.IsFilled = true;
			await this.StepAsync(AppStrings.StartupCheckFilled, cancellationToken);

			// Each is read from the app's own resources, and its money and dates need the culture's data
			foreach (Starter starter in Starter.All)
			{
				designer.ClearModel();
				starter.OpenIn(new DesignerSurface(designer));
				_ = designer.ToDocument(filled: true).ToPdf();
			}

			await this.StepAsync(AppStrings.StartupCheckStarters, cancellationToken);

			designer.ClearModel();
			designer.Open(StartupCheck.SampleTemplate());

			byte[] filled = designer.ToDocument(filled: true).ToPdf();
			byte[] designed = designer.ToDocument(filled: false).ToPdf();
			await output.WriteLineAsync(string.Format(CultureInfo.CurrentCulture, AppStrings.StartupCheckPdf, filled.Length, designed.Length));

			// Laid out anew first, as the print dialog does to save with the print settings
			using (MemoryStream pdf = new MemoryStream(StartupCheck.LayOut(filled), writable: false))
			using (IRasterDocument document = new PdfiumRasterizer().Open(pdf))
			{
				byte[] pixels = new byte[64 * 64 * 4];
				document.RenderBand(0, RasterBand.Create(64, 64, 0, 64), pixels);
			}

			await output.WriteLineAsync(AppStrings.StartupCheckDrawn);

			await StartupCheck.OpenAndCloseAsync(makePrintDialog(), window, filled, cancellationToken);
			await this.StepAsync(AppStrings.StartupCheckPrinting, cancellationToken);

			await output.WriteLineAsync(AppStrings.StartupCheckPassed);

			return 0;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			await error.WriteLineAsync(string.Format(CultureInfo.CurrentCulture, AppStrings.StartupCheckTimedOut, StartupCheck.TimeLimit.TotalSeconds));

			return 1;
		}
		catch (Exception exception)
		{
			// Whatever went wrong, the check fails and says why, rather than leaving the process to crash
			await error.WriteLineAsync(string.Format(CultureInfo.CurrentCulture, AppStrings.StartupCheckFailed, exception));

			return 1;
		}
	}

	/// <summary>
	/// Makes a PDF with a document's first page twice on one page, in grey.
	/// </summary>
	/// <param name="pdf">The document.</param>
	/// <returns>The new PDF.</returns>
	private static byte[] LayOut(byte[] pdf)
	{
		using MemoryStream source = new MemoryStream(pdf, writable: false);
		using MemoryStream made = new MemoryStream();

		PdfSheet sheet = new PdfSheet
		{
			Size = new PageSize(842, 595),
			Placements = [new PdfPlacement(0, 0, 0, 421, 595), new PdfPlacement(0, 421, 0, 421, 595)]
		};

		new PdfiumRasterizer().Compose(PrintContent.FromPdf(source), [sheet], made, new PdfComposeOptions { IsGrayscale = true });

		return made.ToArray();
	}

	/// <summary>
	/// Opens the print dialog on a document, gives it time to look for printers and draw, and closes it.
	/// </summary>
	/// <param name="dialog">The dialog.</param>
	/// <param name="owner">The window it belongs to.</param>
	/// <param name="pdf">The document.</param>
	/// <param name="cancellationToken">Ends it at the time limit.</param>
	/// <returns>A task that completes when it is closed.</returns>
	private static async Task OpenAndCloseAsync(PrintDialog dialog, Window owner, byte[] pdf, CancellationToken cancellationToken)
	{
		using MemoryStream stream = new MemoryStream(pdf, writable: false);
		using CancellationTokenSource closing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		closing.CancelAfter(StartupCheck.DrawWait);

		try
		{
			await dialog.ChooseAsync(owner, PrintSource.FromContent(PrintContent.FromPdf(stream)), closing.Token);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			// Closed, as it was to be
		}
	}

	/// <summary>
	/// Gives the canvas time to lay out and draw, then fails on anything unhandled, or records the step.
	/// </summary>
	/// <param name="step">What was done.</param>
	/// <param name="cancellationToken">Ends it at the time limit.</param>
	/// <returns>A task that completes when the step is recorded.</returns>
	/// <exception cref="InvalidOperationException">Something reached the UI thread unhandled.</exception>
	private async Task StepAsync(string step, CancellationToken cancellationToken)
	{
		await Task.Delay(StartupCheck.DrawWait, cancellationToken);
		await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background, cancellationToken);

		if (this.unhandled.Count > 0)
		{
			throw new InvalidOperationException(this.unhandled[0].Message, this.unhandled[0]);
		}

		await output.WriteLineAsync(step);
	}
}
