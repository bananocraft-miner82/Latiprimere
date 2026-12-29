using Microsoft.Extensions.Hosting;

namespace Latiprimere.CloudPrinting.Proxy.Hosting;

/// <summary>
/// Starts the registered <see cref="CloudPrintProxy"/> with the host, and stops it with the host, letting a job being
/// sent finish within the host's shutdown time.
/// </summary>
internal sealed class CloudPrintProxyHostedService : IHostedService
{
	private readonly CloudPrintProxy proxy; // The proxy

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintProxyHostedService"/> class.
	/// </summary>
	/// <param name="proxy">The proxy.</param>
	public CloudPrintProxyHostedService(CloudPrintProxy proxy)
	{
		ArgumentNullException.ThrowIfNull(proxy);

		this.proxy = proxy;
	}

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		return this.proxy.StartAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task StopAsync(CancellationToken cancellationToken)
	{
		return this.proxy.StopAsync(cancellationToken);
	}
}
