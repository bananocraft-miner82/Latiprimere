namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A print system of fake printers, for Latiprimere's own catalog, so the tests hear the catalog's real spans,
/// metrics and logs: or one that fails, which the catalog skips.
/// </summary>
internal sealed class FakePrintSystem : IPrintSystem
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakePrintSystem"/> class.
	/// </summary>
	/// <param name="name">Its name, which the tests look for in what was collected.</param>
	/// <param name="failure">An exception every call throws, or null.</param>
	public FakePrintSystem(string name, Exception? failure = null)
	{
		this.Name = name;
		this.Failure = failure;
	}

	/// <inheritdoc/>
	public string Name { get; }

	/// <inheritdoc/>
	public bool IsSupported
	{
		get
		{
			return true;
		}
	}

	/// <summary>Gets the exception every call throws, or null.</summary>
	public Exception? Failure { get; }

	/// <summary>Gets its printers.</summary>
	public List<FakePrinter> Printers { get; } = [];

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult<IReadOnlyList<PrinterInfo>>([.. this.Printers.Select(printer => printer.Info)]);
	}

	/// <inheritdoc/>
	public Task<IPrinter?> FindPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult<IPrinter?>(this.Printers.Find(printer => printer.Info.Id == printerId));
	}

	/// <inheritdoc/>
	public Task<IPrinter?> FindDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		this.ThrowIfFailing();

		return Task.FromResult<IPrinter?>(this.Printers.FirstOrDefault());
	}

	/// <inheritdoc/>
	public void Dispose()
	{
	}

	/// <summary>
	/// Throws the exception the test set, if any.
	/// </summary>
	private void ThrowIfFailing()
	{
		if (this.Failure != null)
		{
			throw this.Failure;
		}
	}
}
