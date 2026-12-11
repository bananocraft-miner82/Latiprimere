namespace Latiprimere.Preview.Tests.Fakes;

/// <summary>
/// A printer that gives capabilities and nothing else.
/// </summary>
internal sealed class CapabilitiesPrinter : IPrinter
{
	/// <summary>Gets the printer's information.</summary>
	public PrinterInfo Info { get; } = new PrinterInfo { Id = "test:office", Name = "Office" };

	/// <summary>Gets or sets the capabilities <see cref="GetCapabilitiesAsync"/> gives.</summary>
	public PrinterCapabilities Capabilities { get; set; } = new PrinterCapabilities();

	/// <summary>Gets how many times the capabilities were read.</summary>
	public int CapabilityReads { get; private set; }

	/// <summary>Not used.</summary>
	/// <param name="content">The content.</param>
	/// <param name="options">The options.</param>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>Never returns.</returns>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <summary>Not used.</summary>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>Never returns.</returns>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <summary>Gives <see cref="Capabilities"/>.</summary>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>The capabilities.</returns>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		this.CapabilityReads++;

		return Task.FromResult(this.Capabilities);
	}
}
