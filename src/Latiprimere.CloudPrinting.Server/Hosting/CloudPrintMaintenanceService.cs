using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Server.Queue;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Server.Hosting;

/// <summary>
/// Ends jobs that have waited too long and deletes old ones, every minute. It needs the store, so one that can't be opened
/// stops the application from starting.
/// </summary>
internal sealed class CloudPrintMaintenanceService : BackgroundService
{
	/// <summary>
	/// How often it is done.
	/// </summary>
	internal static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

	private readonly CloudPrintQueue queue;  // The printers and jobs
	private readonly ILogger logger;         // Where to log

	/// <summary>
	/// Initialises a new instance of the <see cref="CloudPrintMaintenanceService"/> class.
	/// </summary>
	/// <param name="queue">The printers and jobs.</param>
	/// <param name="logger">Where to log.</param>
	internal CloudPrintMaintenanceService(CloudPrintQueue queue, ILogger logger)
	{
		this.queue = queue;
		this.logger = logger;
	}

	/// <inheritdoc/>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The store can be the application's own, and a failure now needn't be one in a minute.")]
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		bool isFirst = true;

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				await this.queue.CleanUpAsync(isFirst, stoppingToken).ConfigureAwait(false);
				isFirst = false;
			}
			catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
			{
				CloudPrintLog.CleanUpFailed(this.logger, exception);
			}

			await Task.Delay(CloudPrintMaintenanceService.Interval, this.queue.TimeProvider, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
		}
	}
}
