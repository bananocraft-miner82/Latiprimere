namespace Latiprimere.Outbox.Tests.Fakes;

/// <summary>
/// A catalog of scripted printers, whose lookups fail, or wait, when told to.
/// </summary>
internal sealed class ScriptedCatalog : IPrinterCatalog
{
	private readonly Dictionary<string, ScriptedPrinter> printers = new Dictionary<string, ScriptedPrinter>(StringComparer.Ordinal);
	private int lookups;                                                // How many lookups there have been

	/// <summary>
	/// Gets or sets what a lookup throws for a printer, or <see langword="null"/> to find it.
	/// </summary>
	public Func<string, Exception?>? LookupFailure { get; set; }

	/// <summary>
	/// Gets or sets what each lookup waits for, as one of a printer that doesn't answer does.
	/// </summary>
	public TaskCompletionSource? LookupGate { get; set; }

	/// <summary>
	/// Gets how many lookups there have been.
	/// </summary>
	public int Lookups
	{
		get
		{
			return Volatile.Read(ref this.lookups);
		}
	}

	/// <summary>
	/// Adds a printer.
	/// </summary>
	/// <param name="printerId">Its identifier.</param>
	/// <returns>The printer.</returns>
	public ScriptedPrinter Add(string printerId)
	{
		ScriptedPrinter printer = new ScriptedPrinter(printerId);
		this.printers.Add(printerId, printer);

		return printer;
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<PrinterInfo>>(this.printers.Values.Select(printer => printer.Info).ToList());
	}

	/// <inheritdoc/>
	public async Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		Interlocked.Increment(ref this.lookups);

		if (this.LookupGate is TaskCompletionSource gate)
		{
			await gate.Task.WaitAsync(cancellationToken);
		}

		if (this.LookupFailure?.Invoke(printerId) is Exception failure)
		{
			throw failure;
		}

		return this.printers.TryGetValue(printerId, out ScriptedPrinter? printer) ? printer : throw PrinterNotFoundException.FromPrinterId(printerId);
	}

	/// <inheritdoc/>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IPrinter?>(null);
	}
}
