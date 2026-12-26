using Microsoft.Extensions.Hosting;

namespace Latiprimere.Outbox.Hosting;

/// <summary>
/// Starts the registered <see cref="PrintOutbox"/> with the host, and stops it with the host, letting jobs being
/// sent finish within the host's shutdown time.
/// </summary>
internal sealed class OutboxHostedService : IHostedService
{
	private readonly PrintOutbox outbox; // The outbox

	/// <summary>
	/// Initialises a new instance of the <see cref="OutboxHostedService"/> class.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	public OutboxHostedService(PrintOutbox outbox)
	{
		ArgumentNullException.ThrowIfNull(outbox);

		this.outbox = outbox;
	}

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		return this.outbox.StartAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task StopAsync(CancellationToken cancellationToken)
	{
		return this.outbox.StopAsync(cancellationToken);
	}
}
