using Latiprimere.Outbox.Sending;
using Latiprimere.Outbox.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Outbox;

/// <summary>
/// A durable outbox: jobs for a printer that is off wait on disk and are sent when it is back, for hours if need
/// be, one at a time for each printer and in order, and never risked twice on paper.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="EnqueueAsync(string, IReadOnlyList{PrintContent}, PrintOptions, CancellationToken)"/> returns once the
/// job and its documents are on disk; the job is then sent in the background, at once if its printer is on. While
/// nothing reaches the printer, because it can't be reached, is busy or isn't accepting jobs, the job is retried,
/// waiting from 30 seconds, doubling to 5 minutes, until <see cref="PrintOutboxOptions.RetryFor"/> runs out. Any
/// other failure, such as a refusal or a connection lost during the upload, fails it at once.
/// </para>
/// <para>
/// Printers are looked up through the catalog at each attempt, by ID, as one that is off can't be. Start the outbox
/// with <see cref="StartAsync"/> and stop it with <see cref="StopAsync"/>, or register it with
/// <c>AddLatiprimereOutbox</c>, which starts and stops it with the host. It can be started once.
/// </para>
/// <para>
/// The folder is opened when the outbox is first used, by starting it, adding a job or looking jobs up, which takes
/// its lock and loads the jobs left in it. A job found being sent when an outbox last stopped becomes
/// <see cref="OutboxJobState.Unknown"/> then, unless <see cref="PrintOutboxOptions.ResendUnknown"/> is set. Nothing
/// is sent until the outbox is started.
/// </para>
/// </remarks>
public sealed class PrintOutbox : IAsyncDisposable, IDisposable
{
	private readonly IPrinterCatalog catalog;                          // Where printers are looked up
	private readonly string directory;                                 // The folder, in full
	private readonly OutboxSenderSettings settings;                    // How jobs are retried and kept
	private readonly ILogger logger;                                   // Where to log
	private readonly TimeProvider timeProvider;                        // The clock
	private readonly SemaphoreSlim opening = new SemaphoreSlim(1, 1);  // Held while the folder is opened
	private OutboxStore? store;                                        // The folder, once opened
	private volatile OutboxSender? sender;                             // The sender, once the folder is opened
	private volatile bool stopped;                                     // Whether it was stopped before it was opened
	private int isDisposed;                                            // 1 once disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintOutbox"/> class. Nothing is read or written until it is
	/// started or a job is added.
	/// </summary>
	/// <param name="catalog">Where the printers are looked up.</param>
	/// <param name="options">Where the jobs are kept, and for how long they are retried and kept; copied.</param>
	/// <param name="loggerFactory">Where to log, or <see langword="null"/> for nowhere.</param>
	/// <param name="timeProvider">The clock, or <see langword="null"/> for the system's.</param>
	/// <exception cref="ArgumentException">The folder is missing, or a time is negative, zero where it can't be,
	/// or longer than <see cref="PrintOutboxOptions.MaximumTime"/>.</exception>
	public PrintOutbox(IPrinterCatalog catalog, PrintOutboxOptions options, ILoggerFactory? loggerFactory = null, TimeProvider? timeProvider = null)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		PrintOutbox.Validate(options);

		this.catalog = catalog;
		this.directory = Path.GetFullPath(options.Directory);

		this.settings = new OutboxSenderSettings
		{
			RetryFor        = options.RetryFor,
			KeepFinishedFor = options.KeepFinishedFor,
			ResendUnknown   = options.ResendUnknown
		};

		this.logger = loggerFactory?.CreateLogger(OutboxLog.Category) ?? NullLogger.Instance;
		this.timeProvider = timeProvider ?? TimeProvider.System;
	}

	/// <summary>
	/// Starts sending the jobs waiting in the folder, opening it if it isn't yet.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once started.</returns>
	/// <exception cref="IOException">Another outbox, in this process or another, has the folder.</exception>
	/// <exception cref="InvalidOperationException">It was started before.</exception>
	public Task StartAsync(CancellationToken cancellationToken = default)
	{
		return this.StartCoreAsync(cancellationToken);
	}

	/// <summary>
	/// Stops sending. Jobs being sent are let finish, unless the token is cancelled first: then a job being uploaded
	/// becomes <see cref="OutboxJobState.Unknown"/>. Waiting jobs stay on disk, for the next start.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting for jobs being sent.</param>
	/// <returns>A task that completes once stopped.</returns>
	public Task StopAsync(CancellationToken cancellationToken = default)
	{
		OutboxSender? current = this.sender;

		if (current is null)
		{
			this.stopped = true;

			return Task.CompletedTask;
		}

		return current.StopAsync(cancellationToken);
	}

	/// <summary>
	/// Adds a job of one document.
	/// </summary>
	/// <param name="printerId">The printer it is for, as the catalog knows it.</param>
	/// <param name="content">The document, read from its stream's position to its end before this returns.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="cancellationToken">A token to stop adding it; once added, it is kept.</param>
	/// <returns>The job, on disk.</returns>
	/// <exception cref="NotSupportedException">The job has a secret that would be kept on disk: a PDF's password,
	/// <see cref="PrintOptions.ReleasePin"/>, <see cref="PrintOptions.AccountId"/> or
	/// <see cref="PrintOptions.AccountingUserId"/>.</exception>
	/// <exception cref="IOException">The folder can't be written, or another outbox has it.</exception>
	/// <exception cref="InvalidOperationException">The outbox has been stopped.</exception>
	[System.Diagnostics.CodeAnalysis.SuppressMessage
	(
		"ApiDesign",
		"RS0027:API with optional parameter(s) should have the most parameters amongst its public overloads",
		Justification = "The list overload has as many parameters, told apart by the second one's type, and takes no optional one, as IPrinter.SubmitAsync's (ADR 0087)."
	)]
	public Task<OutboxJob> EnqueueAsync(string printerId, PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(content);

		return this.EnqueueAsync(printerId, [content], options, cancellationToken);
	}

	/// <summary>
	/// Adds a job of several documents, printed as one job (<see cref="PrinterCapabilities.SupportsMultipleDocuments"/>).
	/// </summary>
	/// <param name="printerId">The printer it is for, as the catalog knows it.</param>
	/// <param name="documents">The documents, in order, each read from its stream's position to its end before this
	/// returns.</param>
	/// <param name="options">How to print them.</param>
	/// <param name="cancellationToken">A token to stop adding it; once added, it is kept. Not optional, as one document's
	/// overload has it so.</param>
	/// <returns>The job, on disk.</returns>
	/// <exception cref="ArgumentException">There are no documents, or one is given twice.</exception>
	/// <exception cref="NotSupportedException">The job has a secret that would be kept on disk: a PDF's password,
	/// <see cref="PrintOptions.ReleasePin"/>, <see cref="PrintOptions.AccountId"/> or
	/// <see cref="PrintOptions.AccountingUserId"/>.</exception>
	/// <exception cref="IOException">The folder can't be written, or another outbox has it.</exception>
	/// <exception cref="InvalidOperationException">The outbox has been stopped.</exception>
	public Task<OutboxJob> EnqueueAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(printerId);
		ArgumentNullException.ThrowIfNull(documents);
		ArgumentNullException.ThrowIfNull(options);

		return this.EnqueueCoreAsync(printerId, documents, options, reference: null, cancellationToken);
	}

	/// <summary>
	/// Adds a job of one document that came from elsewhere, keeping what it is known by there with it, in one write
	/// (ADR 0094).
	/// </summary>
	/// <param name="printerId">The printer it is for, as the catalog knows it.</param>
	/// <param name="content">The document.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="reference">What it is known by where it came from, <see cref="OutboxJob.Reference"/>.</param>
	/// <param name="cancellationToken">A token to stop adding it; once added, it is kept.</param>
	/// <returns>The job, on disk.</returns>
	internal Task<OutboxJob> EnqueueAsync(string printerId, PrintContent content, PrintOptions options, string reference, CancellationToken cancellationToken)
	{
		return this.EnqueueCoreAsync(printerId, [content], options, reference, cancellationToken);
	}

	/// <summary>
	/// Gets a job.
	/// </summary>
	/// <param name="id">The job's identifier, <see cref="OutboxJob.Id"/>.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job, or <see langword="null"/> if there is none, or it finished longer ago than
	/// <see cref="PrintOutboxOptions.KeepFinishedFor"/>.</returns>
	/// <exception cref="IOException">The folder can't be read, or another outbox has it.</exception>
	/// <exception cref="InvalidOperationException">The outbox was stopped before it was used.</exception>
	public Task<OutboxJob?> GetJobAsync(string id, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(id);

		return this.GetJobCoreAsync(id, cancellationToken);
	}

	/// <summary>
	/// Gets every job in the outbox, waiting or finished within <see cref="PrintOutboxOptions.KeepFinishedFor"/>, in
	/// the order they were queued.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The jobs.</returns>
	/// <exception cref="IOException">The folder can't be read, or another outbox has it.</exception>
	/// <exception cref="InvalidOperationException">The outbox was stopped before it was used.</exception>
	public async Task<IReadOnlyList<OutboxJob>> GetJobsAsync(CancellationToken cancellationToken = default)
	{
		OutboxSender opened = await this.OpenAsync(cancellationToken).ConfigureAwait(false);

		return opened.GetJobs().Select(record => new OutboxJob(opened, record)).ToList();
	}

	/// <summary>
	/// Tries a printer's waiting jobs at once, without waiting for their next attempt, as when the application knows
	/// the printer is back.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once the printer's jobs have been told; they are sent in the background, once
	/// the outbox is started.</returns>
	/// <exception cref="IOException">The folder can't be read, or another outbox has it.</exception>
	/// <exception cref="InvalidOperationException">The outbox was stopped before it was used.</exception>
	public Task RetryNowAsync(string printerId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(printerId);

		return this.RetryNowCoreAsync(printerId, cancellationToken);
	}

	/// <summary>
	/// Stops the outbox, letting jobs being sent finish, and releases its folder. Blocks until they have:
	/// <see cref="DisposeAsync"/> doesn't, and is to be preferred; this is for containers disposed without it.
	/// </summary>
	public void Dispose()
	{
		this.DisposeAsync().AsTask().GetAwaiter().GetResult();
	}

	/// <summary>
	/// Stops the outbox, letting jobs being sent finish, and releases its folder.
	/// </summary>
	/// <returns>A task that completes once it has.</returns>
	public ValueTask DisposeAsync()
	{
		return Interlocked.Exchange(ref this.isDisposed, 1) == 0 ? this.DisposeCoreAsync() : ValueTask.CompletedTask;
	}

	/// <summary>
	/// Checks options as the outbox needs them.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <exception cref="ArgumentException">The folder is missing, or a time is out of range.</exception>
	internal static void Validate(PrintOutboxOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentException.ThrowIfNullOrWhiteSpace(options.Directory, $"{nameof(options)}.{nameof(PrintOutboxOptions.Directory)}");
		ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.RetryFor, TimeSpan.Zero, $"{nameof(options)}.{nameof(PrintOutboxOptions.RetryFor)}");
		ArgumentOutOfRangeException.ThrowIfGreaterThan(options.RetryFor, PrintOutboxOptions.MaximumTime, $"{nameof(options)}.{nameof(PrintOutboxOptions.RetryFor)}");
		ArgumentOutOfRangeException.ThrowIfLessThan(options.KeepFinishedFor, TimeSpan.Zero, $"{nameof(options)}.{nameof(PrintOutboxOptions.KeepFinishedFor)}");
		ArgumentOutOfRangeException.ThrowIfGreaterThan(options.KeepFinishedFor, PrintOutboxOptions.MaximumTime, $"{nameof(options)}.{nameof(PrintOutboxOptions.KeepFinishedFor)}");
	}

	/// <summary>
	/// Opens the folder and starts sending.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once started.</returns>
	private async Task StartCoreAsync(CancellationToken cancellationToken)
	{
		OutboxSender opened = await this.OpenAsync(cancellationToken).ConfigureAwait(false);
		await opened.StartAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Opens the folder and adds a job.
	/// </summary>
	/// <param name="printerId">The printer it is for.</param>
	/// <param name="documents">Its documents.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="reference">What it is known by where it came from, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to stop adding it.</param>
	/// <returns>The job.</returns>
	private async Task<OutboxJob> EnqueueCoreAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, string? reference, CancellationToken cancellationToken)
	{
		OutboxSender opened = await this.OpenAsync(cancellationToken).ConfigureAwait(false);
		OutboxJobRecord record = await opened.EnqueueAsync(printerId, documents, options, reference, cancellationToken).ConfigureAwait(false);

		return new OutboxJob(opened, record);
	}

	/// <summary>
	/// Opens the folder and looks a job up.
	/// </summary>
	/// <param name="id">The job's identifier.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job, or <see langword="null"/>.</returns>
	private async Task<OutboxJob?> GetJobCoreAsync(string id, CancellationToken cancellationToken)
	{
		OutboxSender opened = await this.OpenAsync(cancellationToken).ConfigureAwait(false);
		OutboxJobRecord? record = opened.GetJob(id);

		return record is null ? null : new OutboxJob(opened, record);
	}

	/// <summary>
	/// Opens the folder and tries a printer's jobs at once.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once its jobs have been told.</returns>
	private async Task RetryNowCoreAsync(string printerId, CancellationToken cancellationToken)
	{
		OutboxSender opened = await this.OpenAsync(cancellationToken).ConfigureAwait(false);
		await opened.RetryNowAsync(printerId, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Opens the folder, once, taking its lock and loading its jobs, so jobs can be added and looked up before the
	/// outbox starts.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The sender.</returns>
	/// <exception cref="IOException">Another outbox has the folder.</exception>
	/// <exception cref="InvalidOperationException">The outbox was stopped first.</exception>
	private async Task<OutboxSender> OpenAsync(CancellationToken cancellationToken)
	{
		ObjectDisposedException.ThrowIf(this.isDisposed != 0, this);

		if (this.sender is OutboxSender opened)
		{
			return opened;
		}

		await this.opening.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			if (this.sender is null)
			{
				if (this.stopped)
				{
					throw new InvalidOperationException(Resources.ExceptionMessages.SenderStopped);
				}

				OutboxStore store = OutboxStore.Open(this.directory, this.logger, this.timeProvider);
				OutboxSender created = new OutboxSender(store, this.catalog, this.settings, this.logger, this.timeProvider, Random.Shared.NextDouble);

				try
				{
					await created.LoadAsync(cancellationToken).ConfigureAwait(false);
				}
				catch
				{
					// Released, so the next use can try again
					await created.DisposeAsync().ConfigureAwait(false);
					store.Dispose();

					throw;
				}

				this.store = store;
				this.sender = created;
			}

			return this.sender;
		}
		finally
		{
			this.opening.Release();
		}
	}

	/// <summary>
	/// Stops the outbox, letting jobs being sent finish, and releases its folder.
	/// </summary>
	/// <returns>A task that completes once it has.</returns>
	private async ValueTask DisposeCoreAsync()
	{
		await this.opening.WaitAsync(CancellationToken.None).ConfigureAwait(false);

		try
		{
			if (this.sender is OutboxSender opened)
			{
				await opened.DisposeAsync().ConfigureAwait(false);
			}

			this.store?.Dispose();
		}
		finally
		{
			this.opening.Release();
		}
	}
}
