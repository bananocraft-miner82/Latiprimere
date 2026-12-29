namespace Latiprimere.Dialogs.Avalonia.Previewing;

/// <summary>
/// What a printer says about itself, asked once and kept, so a preview drawn again needn't wait for the printer.
/// </summary>
/// <remarks>
/// A question isn't cancelled when a preview is no longer wanted: the next one has the same question, and would start
/// it over. Used from one thread.
/// </remarks>
internal sealed class PrinterFacts
{
	/// <summary>The areas asked for so far.</summary>
	private readonly Dictionary<MediaSize, Task<PrintableArea?>> areas = [];

	/// <summary>What the printer can do, once asked.</summary>
	private Task<PrinterCapabilities>? capabilities;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterFacts"/> class.
	/// </summary>
	/// <param name="printer">The printer.</param>
	public PrinterFacts(IPrinter printer)
	{
		ArgumentNullException.ThrowIfNull(printer);

		this.Printer = printer;
	}

	/// <summary>Gets the printer.</summary>
	public IPrinter Printer { get; }

	/// <summary>
	/// Gives what the printer can do.
	/// </summary>
	/// <param name="cancellationToken">Cancels waiting for it.</param>
	/// <returns>What it can do.</returns>
	/// <exception cref="PrintException">The printer couldn't be asked, now or before.</exception>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken)
	{
		this.capabilities ??= Task.Run(() => this.Printer.GetCapabilitiesAsync(CancellationToken.None), CancellationToken.None);

		return this.capabilities.WaitAsync(cancellationToken);
	}

	/// <summary>
	/// Gives what the printer can do, with where it can print on a paper size: a Windows queue's capabilities leave that
	/// out, and it answers only for the size asked.
	/// </summary>
	/// <param name="known">What it can do.</param>
	/// <param name="paper">The paper size.</param>
	/// <param name="cancellationToken">Cancels waiting for it.</param>
	/// <returns>What it can do, with the area if the printer gives it.</returns>
	public async Task<PrinterCapabilities> AddAreaAsync(PrinterCapabilities known, MediaSize paper, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(known);
		ArgumentNullException.ThrowIfNull(paper);

		if (known.FindPrintableArea(paper) is not null)
		{
			return known;
		}

		return await this.GetAreaAsync(paper, cancellationToken).ConfigureAwait(true) is PrintableArea area
			? known with { PrintableAreas = [area, .. known.PrintableAreas] }
			: known;
	}

	/// <summary>
	/// Asks the printer where it can print on a paper size.
	/// </summary>
	/// <param name="paper">The paper size.</param>
	/// <param name="cancellationToken">Cancels waiting for it.</param>
	/// <returns>The area, or <see langword="null"/> if the printer doesn't say, or can't be asked.</returns>
	public async Task<PrintableArea?> GetAreaAsync(MediaSize paper, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(paper);

		if (!this.areas.TryGetValue(paper, out Task<PrintableArea?>? asked))
		{
			asked = Task.Run(() => this.Printer.GetPrintableAreaAsync(paper, CancellationToken.None), CancellationToken.None);
			this.areas.Add(paper, asked);
		}

		try
		{
			return await asked.WaitAsync(cancellationToken).ConfigureAwait(true);
		}
		catch (PrintException)
		{
			// A page is worth showing, and printing, without knowing its margins
			return null;
		}
	}
}
