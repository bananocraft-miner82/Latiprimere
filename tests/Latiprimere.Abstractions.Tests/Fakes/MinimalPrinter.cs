namespace Latiprimere.Abstractions.Tests.Fakes;

/// <summary>
/// A printer that implements only what <see cref="IPrinter"/> requires, as one written for an earlier version would,
/// so the default implementations of the rest can be tested.
/// </summary>
internal sealed class MinimalPrinter : IPrinter
{
	/// <summary>Gets the printer's information.</summary>
	public PrinterInfo Info { get; } = new PrinterInfo { Id = "own:office", Name = "Office" };

	/// <summary>Gets the documents submitted one at a time, with their options, in order.</summary>
	public List<(PrintContent Content, PrintOptions Options)> Submitted { get; } = [];

	/// <summary>Records the document, as a printer of an application's own would print it.</summary>
	/// <param name="content">The content.</param>
	/// <param name="options">The options.</param>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>A job.</returns>
	public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		this.Submitted.Add((content, options));

		return Task.FromResult<IPrintJob>(new MinimalPrintJob());
	}

	/// <summary>Not used.</summary>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>Never returns.</returns>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <summary>Gets or sets the capabilities <see cref="GetCapabilitiesAsync"/> gives.</summary>
	public PrinterCapabilities Capabilities { get; set; } = new PrinterCapabilities();

	/// <summary>Gives <see cref="Capabilities"/>.</summary>
	/// <param name="cancellationToken">The token.</param>
	/// <returns>The capabilities.</returns>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.Capabilities);
	}
}
