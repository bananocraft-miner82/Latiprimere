using Latiprimere.Demo.Settings;
using Latiprimere.Outbox;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// The demo's outbox, in an Outbox folder beside its settings. It starts once the print services are first built,
/// sending the jobs left waiting when the demo last closed, and stops as the demo closes.
/// </summary>
internal sealed partial class DemoOutbox : IDemoOutbox, IDisposable, IAsyncDisposable
{
	/// <summary>
	/// The folder's name, in the demo's data folder.
	/// </summary>
	internal const string FolderName = "Outbox";

	private readonly IPrintServices printServices;                     // Latiprimere, built from the settings
	private readonly PrintOutbox outbox;                               // The outbox
	private readonly ILogger logger;                                   // Where a start that failed is logged
	private readonly SemaphoreSlim starting = new SemaphoreSlim(1, 1); // Held while starting
	private bool isStarted;                                            // Whether it has started

	/// <summary>
	/// Initialises a new instance of the <see cref="DemoOutbox"/> class.
	/// </summary>
	/// <param name="printServices">Latiprimere, built from the settings, whose catalog finds the printers.</param>
	/// <param name="paths">Where the demo keeps its files.</param>
	/// <param name="loggerFactory">The demo's logging, which the outbox logs through.</param>
	public DemoOutbox(IPrintServices printServices, IDemoPaths paths, ILoggerFactory loggerFactory)
	{
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(loggerFactory);

		this.printServices = printServices;
		this.Folder = Path.Combine(paths.DataDirectory, DemoOutbox.FolderName);
		this.outbox = new PrintOutbox(new CurrentCatalog(printServices), new PrintOutboxOptions { Directory = this.Folder }, loggerFactory);
		this.logger = loggerFactory.CreateLogger<DemoOutbox>();
		this.printServices.Changed += this.OnPrintServicesChanged;
	}

	/// <inheritdoc/>
	public event EventHandler<OutboxJob>? JobQueued;

	/// <inheritdoc/>
	public string Folder { get; }

	/// <summary>
	/// Gets the start last tried as the print services were built, which the tests wait for.
	/// </summary>
	public Task StartTask { get; private set; } = Task.CompletedTask;

	/// <inheritdoc/>
	public async Task<OutboxJob> EnqueueAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(documents);

		await this.StartAsync(cancellationToken);

		OutboxJob job = documents.Count == 1
			? await this.outbox.EnqueueAsync(printerId, documents[0], options, cancellationToken)
			: await this.outbox.EnqueueAsync(printerId, documents, options, cancellationToken);

		this.JobQueued?.Invoke(this, job);

		return job;
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<OutboxJob>> GetJobsAsync(CancellationToken cancellationToken)
	{
		await this.StartAsync(cancellationToken);

		return await this.outbox.GetJobsAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task RetryNowAsync(string printerId, CancellationToken cancellationToken)
	{
		return this.outbox.RetryNowAsync(printerId, cancellationToken);
	}

	/// <summary>
	/// Stops the outbox, letting a job being sent finish, and releases its folder.
	/// </summary>
	public void Dispose()
	{
		this.printServices.Changed -= this.OnPrintServicesChanged;
		this.outbox.Dispose();
		this.starting.Dispose();
	}

	/// <summary>
	/// Stops the outbox, letting a job being sent finish, and releases its folder.
	/// </summary>
	/// <returns>A task that completes once it has.</returns>
	public async ValueTask DisposeAsync()
	{
		this.printServices.Changed -= this.OnPrintServicesChanged;
		await this.outbox.DisposeAsync();
		this.starting.Dispose();
	}

	/// <summary>
	/// Starts the outbox, once: a start that failed, as when another copy of the demo has the folder, is tried again
	/// next time.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once started.</returns>
	private async Task StartAsync(CancellationToken cancellationToken)
	{
		if (this.isStarted)
		{
			return;
		}

		await this.starting.WaitAsync(cancellationToken);

		try
		{
			if (!this.isStarted)
			{
				await this.outbox.StartAsync(cancellationToken);
				this.isStarted = true;
			}
		}
		finally
		{
			this.starting.Release();
		}
	}

	/// <summary>
	/// Starts the outbox once the print services are built, so jobs left waiting are sent without asking.
	/// </summary>
	/// <param name="sender">The print services.</param>
	/// <param name="e">Nothing.</param>
	private void OnPrintServicesChanged(object? sender, EventArgs e)
	{
		this.StartTask = this.StartQuietlyAsync();
	}

	/// <summary>
	/// Starts the outbox, logging a failure, which the Jobs page shows as it lists the outbox and tries again.
	/// </summary>
	/// <returns>A task that completes once started, or not.</returns>
	private async Task StartQuietlyAsync()
	{
		try
		{
			await this.StartAsync(CancellationToken.None);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException)
		{
			this.LogStartFailed(exception, this.Folder);
		}
	}

	/// <summary>
	/// Logs that the outbox didn't start.
	/// </summary>
	/// <param name="exception">Why.</param>
	/// <param name="folder">Its folder.</param>
	[LoggerMessage(EventId = 4, Level = LogLevel.Warning, Message = "The outbox in {Folder} didn't start.")]
	private partial void LogStartFailed(Exception exception, string folder);
}
