namespace Latiprimere.Abstractions.Tests.Fakes;

/// <summary>
/// A job of an application's own that implements only what <see cref="IPrintJob"/> requires, so its default members
/// are used.
/// </summary>
internal sealed class MinimalPrintJob : IPrintJob
{
	/// <inheritdoc/>
	public string Id { get; } = "7";

	/// <inheritdoc/>
	public string PrinterId { get; } = "own:office";

	/// <inheritdoc/>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(new PrintJobStatus { JobId = this.Id, State = PrintJobState.Pending, Timestamp = DateTimeOffset.UnixEpoch });
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(true);
	}
}
