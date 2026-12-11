namespace Latiprimere.Abstractions.Tests.Fakes;

/// <summary>
/// A printer whose status can't be read, as one that is off or has dropped off the network.
/// </summary>
internal sealed class UnreachablePrinter : IPrinter
{
	/// <inheritdoc/>
	public PrinterInfo Info { get; } = new PrinterInfo { Id = "own:office", Name = "Office" };

	/// <inheritdoc/>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <inheritdoc/>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <summary>
	/// Fails, as reading an unreachable printer does.
	/// </summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>A task that fails with a <see cref="PrintException"/>.</returns>
	public Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromException<PrinterStatus>(new PrintException("The printer didn't answer."));
	}
}
