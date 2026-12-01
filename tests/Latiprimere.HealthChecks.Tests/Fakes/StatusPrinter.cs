namespace Latiprimere.HealthChecks.Tests.Fakes;

/// <summary>
/// A printer that reports a set status, or fails to, for the health check to judge.
/// </summary>
internal sealed class StatusPrinter : IPrinter
{
	/// <summary>
	/// Initialises a new instance of the <see cref="StatusPrinter"/> class.
	/// </summary>
	/// <param name="printerId">The printer's ID.</param>
	public StatusPrinter(string printerId)
	{
		this.Info = new PrinterInfo { Id = printerId, Name = printerId };
	}

	/// <inheritdoc/>
	public PrinterInfo Info { get; }

	/// <summary>Gets or sets the state it reports.</summary>
	public PrinterState State { get; set; } = PrinterState.Idle;

	/// <summary>Gets or sets whether it says it takes jobs.</summary>
	public bool? IsAcceptingJobs { get; set; } = true;

	/// <summary>Gets or sets the message it gives about its state.</summary>
	public string? StateMessage { get; set; }

	/// <summary>Gets or sets the reasons it gives for its state.</summary>
	public IReadOnlyList<string> StateReasons { get; set; } = [];

	/// <summary>Gets or sets the supplies it reports.</summary>
	public IReadOnlyList<PrinterSupply> Supplies { get; set; } = [];

	/// <summary>Gets or sets what reading its status throws, or <see langword="null"/> to report it.</summary>
	public PrintException? Failure { get; set; }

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
	/// Reports the status set, or fails.
	/// </summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The status.</returns>
	public Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		if (this.Failure is not null)
		{
			return Task.FromException<PrinterStatus>(this.Failure);
		}

		PrinterStatus status = new PrinterStatus
		{
			PrinterId       = this.Info.Id,
			State           = this.State,
			StateMessage    = this.StateMessage,
			StateReasons    = this.StateReasons,
			IsAcceptingJobs = this.IsAcceptingJobs,
			Supplies        = this.Supplies,
			Timestamp       = DateTimeOffset.UnixEpoch
		};

		return Task.FromResult(status);
	}
}
