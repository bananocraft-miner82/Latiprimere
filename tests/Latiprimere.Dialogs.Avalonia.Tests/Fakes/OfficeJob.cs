namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A job that was sent, and can be cancelled or not.
/// </summary>
internal sealed class OfficeJob : IPrintJob
{
	/// <inheritdoc/>
	public string Id { get; } = "7";

	/// <inheritdoc/>
	public string PrinterId { get; } = "test:office";

	/// <summary>Gets a value indicating whether it can still be cancelled, or <see langword="null"/> when asking fails.</summary>
	public bool? CanCancel { get; init; } = true;

	/// <summary>Gets a value indicating whether it was cancelled.</summary>
	public bool IsCancelled { get; private set; }

	/// <inheritdoc/>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		this.IsCancelled = this.CanCancel ?? throw new PrintException("It can't be cancelled.");

		return Task.FromResult(this.IsCancelled);
	}
}
