using Latiprimere.Ipp;
using Latiprimere.Windows.Mapping;

namespace Latiprimere.Windows;

/// <summary>
/// Reads a queue's supplies for its status (ADR 0066): from its IPP printer when the queue has an IPP route, else, or
/// when that printer gives none, from its driver through bidirectional communication. Both may ask the printer over
/// the network, so what is read, or that nothing could be, is kept for a minute, only one read runs at a time, and a
/// status waits for one at most a few seconds.
/// </summary>
internal sealed class WindowsSupplyReader
{
	/// <summary>How long what was read is kept.</summary>
	internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

	/// <summary>How long a status waits for a read before giving what was kept.</summary>
	internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);

	private readonly WindowsPrintContext context;                               // Spooler, logger and clock
	private readonly string printerName;                                        // The spooler's name for the queue
	private readonly Func<CancellationToken, Task<IppPrinter?>> findIppPrinter; // The queue's IPP printer, if it has one
	private readonly Lock gate = new Lock();                                    // Guards the three fields below
	private IReadOnlyList<PrinterSupply> kept = Array.Empty<PrinterSupply>();  // What was last read
	private long? keptAt;                                                       // When, or null before the first read
	private Task<IReadOnlyList<PrinterSupply>>? reading;                        // The read under way, if any

	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsSupplyReader"/> class.
	/// </summary>
	/// <param name="context">The print context.</param>
	/// <param name="printerName">The queue's name.</param>
	/// <param name="findIppPrinter">Finds the queue's IPP printer, or gives <see langword="null"/>.</param>
	internal WindowsSupplyReader(WindowsPrintContext context, string printerName, Func<CancellationToken, Task<IppPrinter?>> findIppPrinter)
	{
		this.context = context;
		this.printerName = printerName;
		this.findIppPrinter = findIppPrinter;
	}

	/// <summary>
	/// Gives the queue's supplies: those kept, if read within a minute; else those of a read started now, or already
	/// under way, if it ends within a few seconds; else those kept, while the read goes on.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting; the read itself goes on, for the next status.</param>
	/// <returns>The supplies, or none.</returns>
	internal async Task<IReadOnlyList<PrinterSupply>> ReadAsync(CancellationToken cancellationToken)
	{
		Task<IReadOnlyList<PrinterSupply>> read;
		IReadOnlyList<PrinterSupply> previous;

		lock (this.gate)
		{
			if (this.keptAt is long readAt && this.context.TimeProvider.GetElapsedTime(readAt) < WindowsSupplyReader.Lifetime)
			{
				return this.kept;
			}

			// Started on the thread pool, so it can't finish, and clear the field, before it is set here
			previous = this.kept;
			read = this.reading ??= Task.Run(this.ReadAndKeepAsync);
		}

		try
		{
			return await read.WaitAsync(WindowsSupplyReader.Budget, this.context.TimeProvider, cancellationToken).ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
			return previous;
		}
	}

	/// <summary>
	/// Reads the supplies, and keeps them, or none if they couldn't be read, for a minute; whatever happens, so a read
	/// that fails unexpectedly fails one status, not every one after it.
	/// </summary>
	/// <returns>The supplies.</returns>
	private async Task<IReadOnlyList<PrinterSupply>> ReadAndKeepAsync()
	{
		IReadOnlyList<PrinterSupply> supplies = [];

		try
		{
			supplies = await this.ReadFromIppPrinterOrDriverAsync().ConfigureAwait(false);
		}
		finally
		{
			lock (this.gate)
			{
				this.kept = supplies;
				this.keptAt = this.context.TimeProvider.GetTimestamp();
				this.reading = null;
			}
		}

		return supplies;
	}

	/// <summary>
	/// Reads the supplies from the queue's IPP printer, or its driver.
	/// </summary>
	/// <returns>The supplies, or none.</returns>
	private async Task<IReadOnlyList<PrinterSupply>> ReadFromIppPrinterOrDriverAsync()
	{
		IppPrinter? printer = null;

		try
		{
			printer = await this.findIppPrinter(CancellationToken.None).ConfigureAwait(false);

			if (printer is not null)
			{
				PrinterStatus status = await printer.GetStatusAsync(CancellationToken.None).ConfigureAwait(false);

				if (status.Supplies.Count > 0)
				{
					return status.Supplies;
				}
			}
		}
		catch (Exception exception) when (WindowsSupplyReader.IsIppFailure(exception))
		{
			WindowsLog.IppSuppliesUnavailable(this.context.Logger, this.printerName, exception);
		}

		try
		{
			return WindowsSupplyMapper.ToSupplies(this.context.Spool.GetConsumables(this.printerName));
		}
		catch (PrintException exception)
		{
			WindowsLog.DriverSuppliesUnavailable(this.context.Logger, this.printerName, exception);

			return [];
		}
	}

	/// <summary>
	/// Checks whether an exception is the IPP printer failing to answer, rather than a fault in Latiprimere.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>Whether it is: Latiprimere's own, a network error, a timeout, or an answer that can't be read. The
	/// read isn't cancellable, so a cancellation is a timeout.</returns>
	private static bool IsIppFailure(Exception exception)
	{
		return exception is PrintException or HttpRequestException or IOException or TimeoutException or OperationCanceledException
			|| IppResponseErrors.IsUnreadableData(exception);
	}
}
